using System.Text.Json;
using System.Text.Json.Nodes;
using Reporting.Serialization.Internal;
using Reporting.Styling;

namespace Reporting.Serialization;

/// <summary>Portable JSON theme files containing only style declarations and version metadata.</summary>
public static class ReportThemeSerializer
{
    /// <summary>Maximum accepted UTF-8 document size, also used by the Designer upload control.</summary>
    public const int MaxBytes = 1024 * 1024;

    /// <summary>Writes a deterministic, standalone version 1 theme.</summary>
    public static byte[] Save(ReportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var styles = new JsonObject();
        foreach (var (name, style) in theme.Styles.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            styles[name] = RepJsonWriter.WriteStyle(style);
        }
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new JsonObject
        {
            ["format"] = "omni-report-theme",
            ["schemaVersion"] = 1,
            ["id"] = theme.Id,
            ["version"] = theme.Version,
            ["styles"] = styles
        });
        return bytes.Length <= MaxBytes ? bytes : throw new InvalidDataException("Theme exceeds the size limit.");
    }

    /// <summary>Rejects unknown fields, duplicate keys, external resources and lossy style conversions.</summary>
    public static ReportTheme Load(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxBytes)
        {
            throw new InvalidDataException("Theme exceeds the size limit.");
        }
        try
        {
            var root = JsonNode.Parse(bytes, documentOptions: new JsonDocumentOptions
            {
                MaxDepth = 16,
                AllowDuplicateProperties = false
            }) as JsonObject;
            if (root is not { Count: 5 } || (string?)root["format"] != "omni-report-theme"
                || (int?)root["schemaVersion"] != 1 || root["styles"] is not JsonObject declarations
                || declarations.Count is < 1 or > 512)
            {
                throw new InvalidDataException("Invalid theme document or schema version.");
            }

            var styles = new Dictionary<string, Style>(StringComparer.Ordinal);
            foreach (var (name, node) in declarations)
            {
                var style = RepJsonReader.ReadStyle(node?.AsObject());
                if (!JsonNode.DeepEquals(node, RepJsonWriter.WriteStyle(style)))
                {
                    throw new InvalidDataException("Unsupported theme declaration.");
                }
                styles.Add(name, style);
            }
            return new ReportTheme((string?)root["id"] ?? "", (string?)root["version"] ?? "", styles);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException
            or FormatException or OverflowException or IndexOutOfRangeException or InvalidCastException)
        {
            throw new InvalidDataException("Invalid theme document.", error);
        }
    }
}
