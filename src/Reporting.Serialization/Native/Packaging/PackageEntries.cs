using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Reporting.Serialization.Native;

/// <summary>Validated flat entry namespace. The archive reader never extracts files.</summary>
internal sealed partial class PackageEntries(ReportPackageLimits limits)
{
    private readonly SortedDictionary<string, byte[]> _content = new(StringComparer.Ordinal);
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private int _total;

    internal IEnumerable<KeyValuePair<string, byte[]>> Files => _content;

    [GeneratedRegex(@"\A(?:manifest\.json|report\.json|(?:scripts|resources|localization|subreports)/(?:[a-zA-Z0-9_-][a-zA-Z0-9_.-]*/)*[a-zA-Z0-9_-][a-zA-Z0-9_.-]*)\z", RegexOptions.NonBacktracking)]
    private static partial Regex AllowedPath();

    internal static void ValidatePath(string path)
    {
        if (path.Length > 512 || !AllowedPath().IsMatch(path) || path.Split('/').Any(InvalidPart))
        {
            throw new FormatException($"Invalid package path '{path}'.");
        }
    }

    private static bool InvalidPart(string part)
    {
        var stem = part.Split('.')[0].ToUpperInvariant();
        return part.EndsWith('.') || stem is "CON" or "PRN" or "AUX" or "NUL"
            || stem.Length == 4 && stem[3] is >= '0' and <= '9' && stem[..3] is "COM" or "LPT";
    }

    internal void Add(string path, byte[] data)
    {
        ValidatePath(path);
        if (!_names.Add(path)) throw new FormatException($"Duplicate package entry '{path}'.");
        CheckSize(data.Length);
        _content.Add(path, data);
        _total += data.Length;
    }

    private void CheckSize(long size)
    {
        if (_content.Count >= limits.MaxEntries || size < 0 || size > limits.MaxEntryBytes || size > limits.MaxTotalBytes - _total)
        {
            throw new FormatException("Report package exceeds the configured limits.");
        }
    }

    internal byte[] Require(string path) => _content.TryGetValue(path, out var bytes)
        ? bytes : throw new FormatException($"Missing package entry '{path}'.");

    internal static byte[] ReadBounded(Stream input, int limit)
    {
        using var result = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = input.Read(buffer)) > 0)
        {
            if (count > limit - result.Length) throw new FormatException("Report exceeds the configured byte limit.");
            result.Write(buffer, 0, count);
        }
        return result.ToArray();
    }

    internal static PackageEntries Open(Stream input, ReportPackageLimits limits)
    {
        using var data = new MemoryStream(ReadBounded(input, limits.MaxArchiveBytes), writable: false);
        using var zip = new ZipArchive(data, ZipArchiveMode.Read);
        var entries = new PackageEntries(limits);
        if (zip.Entries.Count > limits.MaxEntries) throw new FormatException("Too many report entries.");
        foreach (var entry in zip.Entries)
        {
            ValidatePath(entry.FullName);
            entries.CheckSize(entry.Length);
            using var source = entry.Open();
            var bytes = ReadBounded(source, checked((int)entry.Length));
            if (bytes.Length != entry.Length) throw new FormatException($"Truncated entry '{entry.FullName}'.");
            entries.Add(entry.FullName, bytes);
        }
        return entries;
    }

    internal void Write(Stream destination)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, bytes) in Files)
            {
                var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var stream = entry.Open();
                stream.Write(bytes);
            }
        }
        if (output.Length > limits.MaxArchiveBytes) throw new FormatException("Package exceeds the archive byte limit.");
        output.WriteTo(destination);
    }
}
