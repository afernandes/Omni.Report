using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal static class PackageManifest
{
    internal const string Format = "omni.report.package";
    internal const string EntryPoint = "report.json";
    internal const string FileName = "manifest.json";

    internal static JsonObject Create(JsonObject report)
    {
        var manifest = new JsonObject
        {
            ["format"] = Format,
            ["packageVersion"] = "1.0",
            ["schemaVersion"] = report.RequiredText("schemaVersion"),
            ["entryPoint"] = EntryPoint
        };
        var features = report.Items("scripts").Select(s => "scripting." + s.RequiredText("languageId"))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (features.Length > 0)
        {
            manifest["requiredFeatures"] = new JsonArray(features.Select(s => (JsonNode?)s).ToArray());
        }
        var components = ComponentIds(report).Distinct().OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        if (components.Length > 0)
        {
            manifest["components"] = new JsonArray(components.Select(component =>
                new JsonObject { ["id"] = component.Id, ["version"] = component.Version }).ToArray());
        }
        return manifest;
    }

    private static IEnumerable<(string Id, string Version)> ComponentIds(JsonNode? node)
    {
        if (node is JsonObject item)
        {
            if (item["componentVersion"] is JsonValue && item["properties"] is JsonObject)
            {
                yield return (item.RequiredText("kind"), item.RequiredText("componentVersion"));
            }
            foreach (var id in item.Where(p => p.Key != "extensions").SelectMany(pair => ComponentIds(pair.Value))) yield return id;
        }
        else if (node is JsonArray list)
        {
            foreach (var id in list.SelectMany(ComponentIds)) yield return id;
        }
    }

    internal static void Validate(JsonObject manifest, JsonObject report)
    {
        var expected = Create(report);
        if (!JsonNode.DeepEquals(expected, manifest))
        {
            throw new FormatException("Unsupported package manifest, missing capability or inconsistent report dependencies.");
        }
    }
}
