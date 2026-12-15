using System.Text.Json;
using System.Text.Json.Serialization;
using Reporting.Geometry;

namespace Reporting.Serialization.Native;

internal sealed class NativeUnit : JsonConverter<Unit>
{
    public override Unit Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        new(reader.GetInt32());

    public override void Write(Utf8JsonWriter writer, Unit value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Mils);
}
