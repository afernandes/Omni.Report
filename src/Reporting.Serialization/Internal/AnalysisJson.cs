using System.Text.Json;
using System.Text.Json.Nodes;
using Reporting.Data;
using Reporting.Serialization.Native;

namespace Reporting.Serialization.Internal;

internal static class AnalysisJson
{
    private static readonly JsonSerializerOptions Options = NativeOptions.Create(Reporting.Components.ReportComponentCatalog.Empty);

    internal static JsonNode Write(AnalysisProjection projection) => JsonSerializer.SerializeToNode(projection, Options)!;

    internal static AnalysisProjection Read(JsonNode node) =>
        node.Deserialize<AnalysisProjection>(Options) ?? throw new JsonException("Missing analysis projection.");
}
