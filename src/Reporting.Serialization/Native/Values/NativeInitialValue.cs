using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reporting.Serialization.Native;

/// <summary>Preserves the runtime scalar type of a variable without persisting CLR names.</summary>
internal sealed class NativeInitialValue : JsonConverter<object>
{
    public override object Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2 ||
            !root.TryGetProperty("type", out var tag) || !root.TryGetProperty("value", out var value))
        {
            throw new JsonException("Expected a typed variable value.");
        }
        var scalar = NativeTypes.Resolve(tag.GetString()!);
        if (scalar == typeof(object)) throw new JsonException("A variable needs a concrete initial type.");
        return value.Deserialize(scalar, options) ?? throw new JsonException("Missing variable value.");
    }

    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("type", NativeTypes.Name(value.GetType()));
        writer.WritePropertyName("value");
        JsonSerializer.Serialize(writer, value, value.GetType(), options);
        writer.WriteEndObject();
    }
}
