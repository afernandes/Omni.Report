using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Reporting.Components;
using Reporting.Elements;

namespace Reporting.Serialization.Native;

internal sealed class NativeElement(ReportComponentCatalog catalog) : JsonConverter<ReportElement>
{
    private static readonly Dictionary<string, Type> BuiltIns = new(StringComparer.Ordinal)
    {
        ["label"] = typeof(LabelElement),
        ["textBox"] = typeof(TextBoxElement),
        ["line"] = typeof(LineElement),
        ["rectangle"] = typeof(RectangleElement),
        ["ellipse"] = typeof(EllipseElement),
        ["image"] = typeof(ImageElement),
        ["barcode"] = typeof(BarcodeElement),
        ["chart"] = typeof(ChartElement),
        ["subreport"] = typeof(SubreportElement),
        ["table"] = typeof(TableElement),
        ["tablix"] = typeof(TablixElement),
        ["map"] = typeof(MapElement),
        ["gauge"] = typeof(GaugeElement),
        ["dataBar"] = typeof(DataBarElement),
        ["sparkline"] = typeof(SparklineElement),
        ["indicator"] = typeof(IndicatorElement)
    };

    private static readonly HashSet<string> Common = new(StringComparer.Ordinal)
    {
        "id", "bounds", "name", "visible", "style", "conditionalFormats", "bookmark",
        "documentMapLabel", "toggleItemId", "initiallyHidden", "action", "bindings", "extensions"
    };

    public override ReportElement Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var node = JsonNode.Parse(ref reader)!.AsObject();
        string kind = node.RequiredText("kind");
        string id = node.RequiredText("id");
        node.Remove("kind");
        if (!BuiltIns.TryGetValue(kind, out var model))
        {
            var registration = catalog.Find(kind)
                ?? throw new JsonException($"Element '{id}' requires the unregistered component '{kind}'.");
            model = registration.ModelType;
            if ((string?)node.Take("componentVersion") != registration.Metadata.Version)
            {
                throw new JsonException($"Unsupported component version for '{kind}'.");
            }
        }

        var properties = node.Take("properties")?.AsObject()
            ?? throw new JsonException($"Missing properties for '{id}'.");
        if (node["bounds"] is not JsonObject || node.Any(p => !Common.Contains(p.Key)))
        {
            throw new JsonException($"Unsupported element envelope for '{id}'.");
        }

        foreach (var key in properties.Select(p => p.Key).ToArray())
        {
            if (Common.Contains(key) || key == "propertyExpressions")
            {
                throw new JsonException($"Reserved property '{key}' on '{id}'.");
            }
            node.Add(key, properties.Take(key));
        }
        NativeExtensions.Transform(node, writing: false);
        NativeBindings.Read(node);
        bool runsOnly = kind == "textBox" &&
            (node["textRuns"] is JsonArray { Count: > 0 } || node["paragraphs"] is JsonArray { Count: > 0 }) && !node.ContainsKey("expression");
        if (runsOnly)
        {
            node["expression"] = new JsonObject { ["$expr"] = "" };
        }
        var result = (ReportElement)node.Deserialize(model, options)!;
        Validate(result);
        return result;
    }

    private static void Validate(ReportElement element)
    {
        if (string.IsNullOrWhiteSpace(element.Id)) throw new JsonException("Missing element ID.");
        if (element is TablixElement matrix && matrix.Cells.Any(cell => cell.RowSpan < 1 || cell.ColumnSpan < 1 ||
            cell.RowIndex < 0 || cell.ColumnIndex < 0))
        {
            throw new JsonException($"Invalid cell position or span in '{element.Id}'.");
        }
    }

    public override void Write(Utf8JsonWriter writer, ReportElement value, JsonSerializerOptions options)
    {
        Validate(value);
        var type = value.GetType();
        var node = JsonSerializer.SerializeToNode(value, type, options)!.AsObject();
        NativeExtensions.Transform(node, writing: true);
        NativeBindings.Write(node);
        var result = new JsonObject();
        if (value is ReportComponentElement)
        {
            var metadata = catalog.Components.FirstOrDefault(c => c.ModelType == type)?.Metadata
                ?? throw new JsonException($"Register the component '{type.Name}' before saving.");
            result["kind"] = metadata.Id;
            result["componentVersion"] = metadata.Version;
        }
        else
        {
            result["kind"] = BuiltIns.Single(pair => pair.Value == type).Key;
        }
        foreach (var key in node.Select(p => p.Key).Where(Common.Contains).ToArray())
            result.Add(key, node.Take(key));
        if (value is TextBoxElement { Expression.Length: 0 } box && (box.TextRuns.Count > 0 || box.Paragraphs.Count > 0))
        {
            node.Remove("expression");
        }
        result["properties"] = node;
        result.WriteTo(writer);
    }
}
