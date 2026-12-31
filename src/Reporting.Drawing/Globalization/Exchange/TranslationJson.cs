using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Reporting.Globalization;

/// <summary>Versioned UTF-8 wire format. No executable metadata is accepted from an exchange file.</summary>
public static class TranslationJson
{
    /// <summary>Maximum encoded bytes per exchange file.</summary>
    public const int MaxBytes = 4 * 1024 * 1024;
    /// <summary>Maximum language and key pairs per exchange file.</summary>
    public const int MaxRows = TranslationCatalog.MaxRows;

    private const string Format = "omni-report-translations";
    private const int Version = 1;

    internal static byte[] Write(IEnumerable<TranslationDifference> rows)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        writer.WriteStartObject();
        writer.WriteString("format", Format);
        writer.WriteNumber("version", Version);
        writer.WriteStartArray("entries");
        foreach (var row in rows)
        {
            writer.WriteStartObject();
            writer.WriteString("language", row.Language);
            writer.WriteString("key", row.Key);
            writer.WriteString("original", row.Original);
            writer.WriteString("text", row.Text);
            writer.WriteEndObject();
            if (writer.BytesCommitted + writer.BytesPending > MaxBytes)
                throw new InvalidDataException("Translation file too large.");
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        if (stream.Length > MaxBytes) throw new InvalidDataException("Translation file too large.");
        return stream.ToArray();
    }

    internal static TranslationReview Read(ReadOnlyMemory<byte> json, TranslationCatalog catalog)
    {
        if (json.Length > MaxBytes) throw new InvalidDataException("Translation file too large.");
        if (json.Span.StartsWith(Encoding.UTF8.Preamble)) json = json[Encoding.UTF8.Preamble.Length..];
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                MaxDepth = 4,
                AllowDuplicateProperties = false
            });
            var root = document.RootElement;
            if (root.GetPropertyCount() != 3 || root.GetProperty("format").GetString() != Format ||
                root.GetProperty("version").GetInt32() != Version)
            {
                throw new InvalidDataException("Unsupported translation format or version.");
            }
            var entries = root.GetProperty("entries");
            if (entries.GetArrayLength() > MaxRows) throw new InvalidDataException("Too many translation rows.");
            var rows = new List<TranslationRow>(entries.GetArrayLength());
            foreach (var item in entries.EnumerateArray())
            {
                if (item.GetPropertyCount() != 4) throw new InvalidDataException("Unexpected translation properties.");
                rows.Add(new(Required(item, "language"), Required(item, "key"),
                    Required(item, "original"), item.GetProperty("text").GetString()));
            }
            return catalog.ReviewRows(rows);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException or ArgumentException)
        {
            throw new InvalidDataException("Invalid translation file.", error);
        }
    }

    private static string Required(JsonElement item, string property) =>
        item.GetProperty(property).GetString() ?? throw new InvalidDataException("Missing translation property.");
}
