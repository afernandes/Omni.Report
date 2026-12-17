using System.Text.Json;
using System.Text.Json.Serialization;
using Reporting.Layout.Internal;

namespace Reporting.Layout;

/// <summary>Stores self-contained physical pages as versioned UTF-8 .repdoc files.</summary>
public static class RenderedReportFile
{
    /// <summary>Default maximum input size in bytes (32 MiB).</summary>
    public const int DefaultMaxBytes = 32 * 1024 * 1024;

    private const string Format = "Omni.Report.Document";
    private static int VersionOf(RenderedReport report) =>
        report.Pages.Any(page => page.Primitives.Any(p => p is Primitives.DrawTextPrimitive { Lines.Count: > 0 })) ? 2 : 1;
    private static readonly JsonSerializerOptions Options = CreateOptions();

    /// <summary>Writes a document at the current position and leaves the destination open.</summary>
    public static void Save(RenderedReport report, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(destination);
        DocumentValidator.Validate(report);
        var envelope = new DocumentEnvelope(Format, VersionOf(report), report.Name, report.PageCount, report.Pages, report.Diagnostics);
        JsonSerializer.Serialize(destination, envelope, Options);
    }

    /// <summary>Replaces the destination only after the temporary file has closed successfully.</summary>
    public static void Save(RenderedReport report, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string target = Path.GetFullPath(path);
        string temp = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
            {
                Save(report, file);
            }
            File.Move(temp, target, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>Reads one complete document, starting at the current position. Leaves the source open.</summary>
    public static RenderedReport Load(Stream source, int maxBytes = DefaultMaxBytes)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        using var input = new MemoryStream();
        byte[] buffer = new byte[Math.Min(maxBytes, 81920)];
        while (true)
        {
            int count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, maxBytes - input.Length + 1));
            if (count == 0) break;
            if (input.Length + count > maxBytes)
            {
                throw new InvalidDataException("Document exceeds the configured byte limit.");
            }
            input.Write(buffer, 0, count);
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<DocumentEnvelope>(
                input.GetBuffer().AsSpan(0, (int)input.Length), Options);
            if (envelope is not { Format: Format, Version: 1 or 2 })
            {
                throw new InvalidDataException("Unknown document format or version.");
            }
            if (envelope.PageCount != envelope.Pages.Count)
            {
                throw new InvalidDataException("Document page count does not match its contents.");
            }

            var report = new RenderedReport(envelope.Name, envelope.Pages) { Diagnostics = envelope.Diagnostics };
            DocumentValidator.Validate(report);
            if (VersionOf(report) != envelope.Version)
            {
                throw new InvalidDataException("Document version does not match its drawing operations.");
            }
            return report;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or FormatException
            or ArgumentException or InvalidOperationException or OverflowException or KeyNotFoundException)
        {
            throw new InvalidDataException("Invalid or incomplete report document.", ex);
        }
    }

    /// <summary>Reads a document from disk with a configurable byte limit.</summary>
    public static RenderedReport Load(string path, int maxBytes = DefaultMaxBytes)
    {
        using var file = File.OpenRead(path);
        return Load(file, maxBytes);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = PreparedPageSerializer.CreateOptions();
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.IgnoreReadOnlyProperties = true;
        options.RespectRequiredConstructorParameters = true;
        options.RespectNullableAnnotations = true;
        options.AllowDuplicateProperties = false;
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.Converters.Add(new PreparedArrayConverter<RenderedPage>());
        options.Converters.Add(new PreparedArrayConverter<PaginationDiagnostic>());
        return options;
    }
}
