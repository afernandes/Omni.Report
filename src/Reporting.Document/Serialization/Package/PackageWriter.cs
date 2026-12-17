using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Reporting.Common;

namespace Reporting.Layout.Internal;

internal static class PackageWriter
{
    internal static void Write(string name, EquatableArray<PaginationDiagnostic> diagnostics,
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
        long expanded = 0;
        long metadata = 0;
        foreach (var page in pages)
        {
            token.ThrowIfCancellationRequested();
            int i = index.Count;
            if (i >= count) throw new InvalidDataException("Unexpected page.");
            DocumentValidator.ValidatePage(page, i);
            sections.AddPage(page, i);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(page, PackageJson.Options);
            if (bytes.Length > limits.MaxPageBytes) throw new InvalidDataException("Page exceeds the configured limit.");
            var setup = page.PageSetup;
            index.Add(new PageDescriptor(bytes.Length, setup.PageWidth.Mils, setup.PageHeight.Mils,
                WriteEntry(PackageJson.PageName(i), bytes)));
        }
        if (index.Count != count) throw new InvalidDataException("Incomplete page sequence.");

        string indexHash = WriteMetadata("index.json", index);
        string sectionsHash = WriteMetadata("sections.json", sections.Sections);
        WriteMetadata("manifest.json", new PackageManifest(PackageJson.Format, PackageJson.Version,
            name, count, diagnostics, indexHash, sectionsHash));

        string WriteMetadata<T>(string path, T value)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(value, PackageJson.Options);
            metadata += bytes.Length;
            if (metadata > limits.MaxMetadataBytes) throw new InvalidDataException("Metadata exceeds the configured limit.");
            return WriteEntry(path, bytes);
        }

        string WriteEntry(string path, byte[] data)
        {
            token.ThrowIfCancellationRequested();
            expanded += data.Length;
            if (expanded > limits.MaxExpandedBytes) throw new InvalidDataException("Expanded document exceeds the configured limit.");
            var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var stream = entry.Open();
            stream.Write(data);
            return Convert.ToHexString(SHA256.HashData(data));
        }
    }
}
