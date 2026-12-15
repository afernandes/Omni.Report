using System.Text.Json;
using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal static class NativeJson
{
    internal static JsonObject Parse(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf])) data = data[3..];
        try
        {
            return JsonNode.Parse(data, documentOptions: new JsonDocumentOptions
            {
                AllowDuplicateProperties = false,
                MaxDepth = 128
            }) as JsonObject ?? throw new JsonException("Expected a report object.");
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Invalid JSON: {ex.Message}", ex);
        }
    }

    internal static byte[] Encode(JsonObject root)
    {
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true, NewLine = "\n", MaxDepth = 128 }))
        {
            root.WriteTo(writer);
        }
        return output.ToArray();
    }
}
