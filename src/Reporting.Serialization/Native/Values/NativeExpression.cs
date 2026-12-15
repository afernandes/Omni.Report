using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reporting.Serialization.Native;

internal sealed class NativeExpression : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject || !reader.Read() || !reader.ValueTextEquals("$expr")
            || !reader.Read() || reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Expected an expression.");
        }

        string text = reader.GetString()!;
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject)
        {
            throw new JsonException("Invalid expression.");
        }
        return text;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("$expr", value);
        writer.WriteEndObject();
    }
}
