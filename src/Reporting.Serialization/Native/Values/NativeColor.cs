using System.Text.Json;
using System.Text.Json.Serialization;
using Reporting.Serialization.Internal;
using Reporting.Styling;

namespace Reporting.Serialization.Native;

internal sealed class NativeColor : JsonConverter<Color>
{
    public override Color Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        Formats.ParseColor(reader.GetString());

    public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToDefinition());
}
