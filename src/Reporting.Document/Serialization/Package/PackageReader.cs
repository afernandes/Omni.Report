using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

namespace Reporting.Layout.Internal;

internal sealed class PackageReader
{
    private readonly ZipArchive _archive;
    private readonly RepDocLimits _limits;
    internal bool HasPageForms { get; }
    internal bool HasPageForm(int index) => _pages[index].FormImageHash is not null;
    internal long ExpansionCost { get; }
    private readonly PageDescriptor[] _pages;
    private readonly Dictionary<string, long> _imageLengths = new(StringComparer.Ordinal);
    // Live pages own the immutable arrays. Navigation alone must not pin every decoded logo.
    private readonly Dictionary<string, WeakReference<byte[]>> _images = new(StringComparer.Ordinal);

    internal PackageManifest Manifest { get; }
    internal IReadOnlyList<ReportSection> Sections { get; }
    internal long ExpandedBytes { get; }

    internal PackageReader(ZipArchive archive, int payloadCount, RepDocLimits limits, CancellationToken token)
    {
        _archive = archive;
        _limits = limits;
        if (archive.Entries.Count != payloadCount + 3) throw new InvalidDataException("Inconsistent directory.");
        long metadata = 0;
        long total = 0;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            bool header = entry.FullName is "manifest.json" or "index.json" or "sections.json";
            if (header) metadata += entry.Length;
            total += entry.Length;
            if (!names.Add(entry.FullName) || entry.Length <= 0 || entry.Length > limits.MaxExpandedBytes ||
                (!header && entry.Length > limits.MaxPageBytes) || metadata > limits.MaxMetadataBytes ||
                total > limits.MaxExpandedBytes)
            {
                throw new InvalidDataException("Duplicate entry or invalid expanded size.");
            }
        }
        ExpandedBytes = total;
        Manifest = PackageJson.Parse<PackageManifest>(Read("manifest.json", null, token));
        int count = Manifest.PageCount;
        if (Manifest.Format != PackageJson.Format || Manifest.Version is not (PackageJson.Version or PackageJson.FormVersion) ||
            count < 0 || count > limits.MaxPages || count > payloadCount || Manifest.Name is null || Manifest.Diagnostics.Any(d => d is null) ||
            Manifest.IndexHash is null || Manifest.SectionsHash is null)
        {
            throw new InvalidDataException("Invalid manifest or unsupported version.");
        }
        _pages = PackageJson.Parse<PageDescriptor[]>(Read("index.json", Manifest.IndexHash, token));
        if (_pages.Length != count) throw new InvalidDataException("Invalid page count.");
        for (int i = 0; i < count; i++)
        {
            var descriptor = _pages[i];
            if (descriptor is null || descriptor.Length != Entry(PackageJson.PageName(i)).Length ||
                descriptor.Sha256 is not { Length: 64 } || !descriptor.Sha256.All(char.IsAsciiHexDigitUpper) ||
                descriptor.AdditionalRectangles < 0 || descriptor.AdditionalRectangles >= limits.MaxPrimitivesPerPage ||
                descriptor.Width < 0 || descriptor.Height < 0)
            {
                throw new InvalidDataException("Invalid page descriptor.");
            }
            ExpansionCost += descriptor.ExpansionCost;
            if (descriptor.FormImageHash is { } formHash)
            {
                HasPageForms = true;
                if (Manifest.Version != PackageJson.FormVersion || RegisterImage(formHash) > limits.MaxFormBytes)
                    throw new InvalidDataException("Unsupported or oversized page form resource.");
            }
            long size = descriptor.Length + RegisterImage(descriptor.WatermarkImageHash);
            if (descriptor.FormImageHash != descriptor.WatermarkImageHash)
                size += descriptor.FormImageHash is { } key ? _imageLengths[key] : 0;
            if (size > limits.MaxPageBytes)
                throw new InvalidDataException("Page resources exceed the page limit.");
        }
        if (!HasPageForms && Manifest.Version == PackageJson.FormVersion)
            throw new InvalidDataException("REPDOC v5 requires an indexed form.");
        if (payloadCount != count + _imageLengths.Count)
            throw new InvalidDataException("Unexpected package entries.");

        var sections = PackageJson.Parse<ReportSection[]>(Read("sections.json", Manifest.SectionsHash, token));
        var occurrences = new HashSet<int>();
        foreach (var section in sections)
        {
            if (section is null || string.IsNullOrWhiteSpace(section.Label) ||
                (uint)section.PageIndex >= (uint)count ||
                section.ParentOccurrenceId is int parent && !occurrences.Contains(parent) ||
                section.OccurrenceId is int id && (id <= 0 || !occurrences.Add(id)))
            {
                throw new InvalidDataException("Invalid document section.");
            }
        }
        Sections = Array.AsReadOnly(sections);
    }

    private long RegisterImage(string? hash)
    {
        if (hash is null) return 0;
        if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigitUpper))
            throw new InvalidDataException("Invalid page image hash.");
        long length = Entry(PackageJson.ImageName(hash)).Length;
        _imageLengths.TryAdd(hash, length);
        return length;
    }

    internal long PageBytes(int index, HashSet<string> countedImages) => _pages[index].Length + _pages[index].ExpansionCost +
        (_pages[index].WatermarkImageHash is { } hash && countedImages.Add(hash) ? _imageLengths[hash] : 0) +
        (_pages[index].FormImageHash is { } form && countedImages.Add(form) ? _imageLengths[form] : 0);

    private static readonly Meter Meter = new("OmniReport");
    private static readonly Histogram<double> PageTime =
        Meter.CreateHistogram<double>("omnireport.repdoc.page.duration", "ms");

    internal RenderedPage GetPage(int index, CancellationToken token, PageContentCache? cache = null)
    {
        if ((uint)index >= (uint)_pages.Length) throw new ArgumentOutOfRangeException(nameof(index));
        var descriptor = _pages[index];
        var start = Stopwatch.GetTimestamp();
        var bytes = Read(PackageJson.PageName(index), descriptor.Sha256, token);
        RecordTime("readAndInflate", start);
        token.ThrowIfCancellationRequested();
        start = Stopwatch.GetTimestamp();
        ReadOnlyMemory<byte> body = default;
        var hit = cache?.Find(bytes, descriptor, out body);
        var page = hit ?? PageDecoder.Decode(bytes, descriptor.AdditionalRectangles, _limits, token);
        RecordTime(hit is null ? "decode" : "reuse", start);
        DocumentValidator.ValidatePage(page, index);
        if (page.PageSetup.PageWidth.Mils != descriptor.Width || page.PageSetup.PageHeight.Mils != descriptor.Height)
        {
            throw new InvalidDataException("Page dimensions differ from the index.");
        }
        if (hit is null) cache?.Store(body, descriptor, page);
        if (descriptor.FormImageHash is { } formHash)
        {
            if (page.PageSetup.Form is not { Data.Count: 0, Expressions: null } form ||
                form.Destinations == Reporting.Paper.PageFormDestination.DesignOnly)
            {
                throw new InvalidDataException("Missing or invalid page form.");
            }
            var restoredForm = form with { Data = ReadImage(formHash, token) };
            restoredForm.Validate(page.PageSetup, _limits.MaxFormPixels);
            page = page with { PageSetup = page.PageSetup with { Form = restoredForm } };
        }
        else if (page.PageSetup.Form != null)
        {
            throw new InvalidDataException("Unindexed page form.");
        }

        if (descriptor.WatermarkImageHash is { } hash)
        {
            if (page.PageSetup.Watermark is not { Image: { Data.Count: 0 } image } mark)
                throw new InvalidDataException("Missing or ambiguous watermark image reference.");
            var restored = mark with { Image = image with { Data = ReadImage(hash, token) } };
            return page with { PageSetup = page.PageSetup with { Watermark = restored } };
        }
        return page;
    }

    private Reporting.Common.EquatableArray<byte> ReadImage(string hash, CancellationToken token)
    {
        if (!_images.TryGetValue(hash, out var cached) || !cached.TryGetTarget(out var data))
        {
            data = Read(PackageJson.ImageName(hash), hash, token);
            _images[hash] = new WeakReference<byte[]>(data);
        }
        return ImmutableCollectionsMarshal.AsImmutableArray(data);
    }

    private static void RecordTime(string phase, long start) =>
        PageTime.Record(Stopwatch.GetElapsedTime(start).TotalMilliseconds,
            new KeyValuePair<string, object?>("phase", phase));

    private ZipArchiveEntry Entry(string name) =>
        _archive.GetEntry(name) ?? throw new InvalidDataException($"Missing entry '{name}'.");

    private byte[] Read(string name, string? hash, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var entry = Entry(name);
        using var stream = entry.Open();
        byte[] data = new byte[(int)entry.Length];
        int position = 0;
        while (position < data.Length)
        {
            token.ThrowIfCancellationRequested();
            int read = stream.Read(data, position, Math.Min(65536, data.Length - position));
            if (read == 0) throw new InvalidDataException("Truncated package entry.");
            position += read;
        }
        if (stream.ReadByte() != -1 || hash is not null && Convert.ToHexString(SHA256.HashData(data)) != hash)
        {
            throw new InvalidDataException($"Integrity check failed for '{name}'.");
        }
        return data;
    }
}
