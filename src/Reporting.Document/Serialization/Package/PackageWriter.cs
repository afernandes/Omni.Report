using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Reporting.Common;
using Reporting.Paper;

namespace Reporting.Layout.Internal;

internal static class PackageWriter
{
    internal static void Write(string name, DocumentGlobalization? globalization, EquatableArray<PaginationDiagnostic> diagnostics,
        int count, IEnumerable<RenderedPage> pages, Stream destination, RepDocLimits limits, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(destination);
        limits.Validate();
        token.ThrowIfCancellationRequested();
        if (name is null || diagnostics.Any(d => d is null) || count < 0 || count > limits.MaxPages)
        {
            throw new InvalidDataException("Invalid document metadata or page count.");
        }

        using var output = new PackageOutput(destination, limits.MaxBytes, token);
        using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var index = new List<PageDescriptor>(count);
        var sections = new ReportSectionIndex();
        var images = new HashSet<string>(StringComparer.Ordinal);
        WatermarkImage? previous = null;
        string? previousHash = null;
        PageForm? previousForm = null;
        string? previousFormHash = null;
        int version = PackageJson.Version;
        long expanded = 0;
        long metadata = 0;
        foreach (var page in pages)
        {
            token.ThrowIfCancellationRequested();
            int i = index.Count;
            if (i >= count) throw new InvalidDataException("Unexpected page.");
            if (page is null || page.Primitives.Count > limits.MaxPrimitivesPerPage)
                throw new InvalidDataException("Missing page or excessive drawing operations.");
            DocumentValidator.ValidatePage(page, i);
            sections.AddPage(page, i);
            var setup = page.PageSetup;
            var stored = page;
            string? imageHash = null;
            long imageLength = 0;
            if (setup.Watermark is { Image: { Data.Count: > 0 } image } mark)
            {
                if (image.Data.Count > limits.MaxPageBytes) throw new InvalidDataException("Watermark exceeds the page limit.");
                var hash = ReferenceEquals(image, previous) ? previousHash! : Convert.ToHexString(SHA256.HashData(image.Data.AsSpan()));
                previous = image;
                previousHash = hash;
                // Reserve entries for every page and the three headers in classic ZIP.
                if (images.Contains(hash) || count + images.Count < 65_531)
                {
                    imageHash = hash;
                    imageLength = image.Data.Count;
                    if (images.Add(hash)) WriteEntry(PackageJson.ImageName(hash), image.Data.AsSpan(), hash);
                    var detached = mark with { Image = image with { Data = default } };
                    stored = page with { PageSetup = setup with { Watermark = detached } };
                }
            }
            string? formHash = null;
            if (setup.Form is { } form)
            {
                PageForm? detachedForm = null;
                if (form.Destinations != PageFormDestination.DesignOnly)
                {
                    if (form.Expressions is not null)
                        throw new InvalidDataException("Resolve form expressions before saving a physical page.");
                    if (form.Data.Count > Math.Min(limits.MaxFormBytes, limits.MaxPageBytes))
                        throw new InvalidDataException("Page form exceeds the configured limit.");
                    form.Validate(setup, limits.MaxFormPixels);
                    version = PackageJson.FormVersion;
                    formHash = ReferenceEquals(form, previousForm) ? previousFormHash!
                        : Convert.ToHexString(SHA256.HashData(form.Data.AsSpan()));
                    previousForm = form;
                    previousFormHash = formHash;
                    if (images.Add(formHash))
                    {
                        if (count + images.Count > 65_531)
                            throw new InvalidDataException("Too many page resources.");
                        WriteEntry(PackageJson.ImageName(formHash), form.Data.AsSpan(), formHash);
                    }
                    if (imageHash != formHash) imageLength += form.Data.Count;
                    detachedForm = form with { Data = default };
                }
                stored = stored with { PageSetup = stored.PageSetup with { Form = detachedForm } };
            }
            var bytes = PageEncoder.Encode(stored, limits, token, out int additional);
            if ((long)bytes.Length + imageLength > limits.MaxPageBytes) throw new InvalidDataException("Page exceeds the configured limit.");
            index.Add(new PageDescriptor(bytes.Length, setup.PageWidth.Mils, setup.PageHeight.Mils,
                WriteEntry(PackageJson.PageName(i), bytes))
            { FormImageHash = formHash, WatermarkImageHash = imageHash, AdditionalRectangles = additional });
        }
        if (index.Count != count) throw new InvalidDataException("Incomplete page sequence.");

        string indexHash = WriteMetadata("index.json", index);
        string sectionsHash = WriteMetadata("sections.json", sections.Sections);
        WriteMetadata("manifest.json", new PackageManifest(PackageJson.Format, version,
            name, count, diagnostics, indexHash, sectionsHash, globalization));

        string WriteMetadata<T>(string path, T value)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(value, PackageJson.Options);
            metadata += bytes.Length;
            if (metadata > limits.MaxMetadataBytes) throw new InvalidDataException("Metadata exceeds the configured limit.");
            return WriteEntry(path, bytes);
        }

        string WriteEntry(string path, ReadOnlySpan<byte> data, string? hash = null)
        {
            token.ThrowIfCancellationRequested();
            expanded += data.Length;
            if (expanded > limits.MaxExpandedBytes) throw new InvalidDataException("Expanded document exceeds the configured limit.");
            var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var stream = entry.Open();
            stream.Write(data);
            return hash ?? Convert.ToHexString(SHA256.HashData(data));
        }
    }
}
