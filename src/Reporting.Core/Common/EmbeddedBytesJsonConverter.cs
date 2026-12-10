using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reporting.Common;

/// <summary>Writes immutable image bytes as a base64 JSON string.</summary>
internal sealed class EmbeddedBytesJsonConverter : JsonConverter<EquatableArray<byte>>
{
    public override EquatableArray<byte> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        => new(reader.GetBytesFromBase64());

    public override void Write(Utf8JsonWriter writer, EquatableArray<byte> value, JsonSerializerOptions options)
        => writer.WriteBase64StringValue(value.ToArray());
}
