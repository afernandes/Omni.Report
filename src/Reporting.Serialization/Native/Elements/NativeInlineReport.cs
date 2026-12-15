using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Reporting.Serialization.Native;

internal sealed class NativeInlineReport : JsonConverter<ReportDefinition>
{
    public override ReportDefinition Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        NativeDocument.Read(JsonNode.Parse(ref reader)!.AsObject(), options);

    public override void Write(Utf8JsonWriter writer, ReportDefinition value, JsonSerializerOptions options) =>
        NativeDocument.Write(value, options).WriteTo(writer);
}
