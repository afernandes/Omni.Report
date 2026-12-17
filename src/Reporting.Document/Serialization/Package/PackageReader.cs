using System.IO.Compression;
using System.Security.Cryptography;

namespace Reporting.Layout.Internal;

internal sealed class PackageReader
{
    private readonly ZipArchive _archive;
    private readonly PageDescriptor[] _pages;

    internal PackageManifest Manifest { get; }
    internal IReadOnlyList<ReportSection> Sections { get; }
    internal long ExpandedBytes { get; }

    internal PackageReader(ZipArchive archive, int count, RepDocLimits limits, CancellationToken token)
    {
        _archive = archive;
        if (archive.Entries.Count != count + 3) throw new InvalidDataException("Inconsistent directory.");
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
        if (Manifest.Format != PackageJson.Format || Manifest.Version != PackageJson.Version ||
            Manifest.PageCount != count || Manifest.Name is null || Manifest.Diagnostics.Any(d => d is null) ||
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
                descriptor.Width < 0 || descriptor.Height < 0)
            {
                throw new InvalidDataException("Invalid page descriptor.");
            }
        }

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

    internal long PageBytes(int index) => _pages[index].Length;

    internal RenderedPage GetPage(int index, CancellationToken token)
    {
        if ((uint)index >= (uint)_pages.Length) throw new ArgumentOutOfRangeException(nameof(index));
        var descriptor = _pages[index];
        var bytes = Read(PackageJson.PageName(index), descriptor.Sha256, token);
        var page = PackageJson.Parse<RenderedPage>(bytes);
        DocumentValidator.ValidatePage(page, index);
        if (page.PageSetup.PageWidth.Mils != descriptor.Width || page.PageSetup.PageHeight.Mils != descriptor.Height)
        {
            throw new InvalidDataException("Page dimensions differ from the index.");
        }
        return page;
    }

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
