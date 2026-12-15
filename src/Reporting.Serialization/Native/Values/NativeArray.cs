using System.Text.Json;
using System.Text.Json.Serialization;
using Reporting.Common;

namespace Reporting.Serialization.Native;

internal sealed class NativeArray<T> : JsonConverter<EquatableArray<T>>
{
    public override EquatableArray<T> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var items = JsonSerializer.Deserialize<T[]>(ref reader, options)
            ?? throw new JsonException("Expected a collection.");
        if (items.Any(item => item is null))
        {
            throw new JsonException("Null collection entry.");
        }
        return new(items);
    }

    public override void Write(Utf8JsonWriter writer, EquatableArray<T> value, JsonSerializerOptions options)
    {
        if (typeof(T) == typeof(byte))
        {
            writer.WriteBase64StringValue((byte[])(object)value.ToArray());
            return;
        }

        writer.WriteStartArray();
        foreach (var item in value)
            JsonSerializer.Serialize(writer, item, options);
        writer.WriteEndArray();
    }
}
