using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

/// <summary>Maps model bytes to content-addressed resources within one definition.</summary>
internal sealed class NativeResources
{
    private readonly Dictionary<string, JsonObject> _resources = new(StringComparer.Ordinal);
    private long _expandedBytes;
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    internal static void Transform(JsonObject report, bool writing)
    {
        var catalog = new NativeResources();
        if (!writing)
        {
            foreach (var resource in report.Items("resources"))
            {
                var id = resource.RequiredText("id");
                resource.RequiredText("mediaType");
                if (resource.Count != 3 || resource["base64"] is null || !catalog._resources.TryAdd(id, resource))
                {
                    throw new JsonException($"Invalid or duplicate embedded resource '{id}'.");
                }
            }
            report.Remove("resources");
            foreach (var module in report.Items("scripts"))
            {
                if (module["source"] is JsonObject source)
                {
                    module["source"] = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(catalog.Resolve(source)));
                }
            }
        }

        if (report["pageSetup"]?["watermark"]?["image"] is JsonObject image)
        {
            catalog.Image(image, "source", writing);
        }
        if (report["pageSetup"]?["form"] is JsonObject form)
        {
            catalog.Image(form, "data", writing);
        }
        catalog.Visit(report, writing);
        if (writing && catalog._resources.Count != 0)
        {
            report["resources"] = new JsonArray(catalog._resources.Values.OrderBy(r => (string?)r["id"], StringComparer.Ordinal).ToArray());
        }
        if (!writing && catalog._resources.Count != catalog._used.Count)
        {
            throw new JsonException("Unused resources cannot be preserved by the layout model.");
        }
    }

    private void Visit(JsonNode? node, bool writing)
    {
        if (node is JsonArray list)
        {
            foreach (var child in list) Visit(child, writing);
        }
        else if (node is JsonObject item)
        {
            if (item["kind"] is JsonValue kind && kind.TryGetValue<string>(out var id)
                && id == "image" && item["properties"] is JsonObject properties)
            {
                Image(properties, "inlineData", writing);
            }
            foreach (var pair in item)
            {
                if (pair.Key is not ("inlineDefinition" or "extensions")) Visit(pair.Value, writing);
            }
        }
    }

    private void Image(JsonObject image, string key, bool writing)
    {
        if (writing && image[key] is JsonValue value)
        {
            var data = value.GetValue<string>();
            if (data.Length == 0)
            {
                image.Remove(key);
                return;
            }
            var bytes = Convert.FromBase64String(data);
            var id = Convert.ToHexStringLower(SHA256.HashData(bytes));
            _resources.TryAdd(id, new JsonObject
            {
                ["id"] = id,
                ["mediaType"] = bytes is [0x89, 0x50, 0x4e, 0x47, ..] ? "image/png"
                    : bytes is [0xff, 0xd8, ..] ? "image/jpeg" : "application/octet-stream",
                ["base64"] = data
            });
            image[key] = new JsonObject { ["$resource"] = id };
        }
        else if (!writing && image[key] is JsonObject reference)
        {
            image[key] = Resolve(reference);
        }
    }

    private string Resolve(JsonObject reference)
    {
        var id = reference.RequiredText("$resource");
        if (reference.Count != 1 || !_resources.TryGetValue(id, out var resource))
        {
            throw new JsonException($"Unresolved resource '{id}'.");
        }
        _used.Add(id);
        string encoded = resource["base64"]!.GetValue<string>();
        _expandedBytes += encoded.Length * 3L / 4;
        if (_expandedBytes > new ReportPackageLimits().MaxTotalBytes)
        {
            throw new JsonException("Expanded resource references exceed the document limit.");
        }
        return encoded;
    }
}
