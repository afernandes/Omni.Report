using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Reporting.Styling;

namespace Reporting.Serialization.Native;

internal sealed class NativeFont : JsonConverter<Font>
{
    public override Font Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var font = JsonNode.Parse(ref reader)!.AsObject();
        string family = font.Take("family")?.GetValue<string>() ?? Font.Default.Family;
        double size = font.Take("size")?.GetValue<double>() ?? Font.Default.Size;
        var style = FontStyle.Regular;
        foreach (var flag in Enum.GetValues<FontStyle>())
        {
            if (flag != FontStyle.Regular && (bool?)font.Take(JsonNamingPolicy.CamelCase.ConvertName(flag.ToString())) == true)
                style |= flag;
        }
        if (font.Count != 0 || size <= 0 || string.IsNullOrWhiteSpace(family))
        {
            throw new JsonException("Unsupported font definition.");
        }
        return new(family, size, style);
    }

    public override void Write(Utf8JsonWriter writer, Font value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("family", value.Family);
        writer.WriteNumber("size", value.Size);
        foreach (var flag in Enum.GetValues<FontStyle>())
        {
            if (flag != FontStyle.Regular && value.Style.HasFlag(flag))
                writer.WriteBoolean(JsonNamingPolicy.CamelCase.ConvertName(flag.ToString()), true);
        }
        writer.WriteEndObject();
    }
}
