using System.Text.Json;
using System.Text.Json.Serialization;
using Reporting.Common;

namespace Reporting.Serialization.Native;

internal sealed class NativeMap<T> : JsonConverter<EquatableDictionary<string, T>>
{
    public override EquatableDictionary<string, T> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        new(JsonSerializer.Deserialize<Dictionary<string, T>>(ref reader, options)
            ?? throw new JsonException("Expected a dictionary."));

    public override void Write(Utf8JsonWriter writer, EquatableDictionary<string, T> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var pair in value.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.WritePropertyName(pair.Key);
            JsonSerializer.Serialize(writer, pair.Value, options);
        }
        writer.WriteEndObject();
    }
}
