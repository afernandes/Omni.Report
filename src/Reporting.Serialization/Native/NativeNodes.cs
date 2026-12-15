using System.Text.Json;
using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal static class NativeNodes
{
    internal static JsonNode? Take(this JsonObject node, string key) =>
        node.Remove(key, out var value) ? value : null;

    internal static string RequiredText(this JsonObject node, string key) =>
        node[key] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text)
            ? text : throw new JsonException($"Expected non-empty text at {node.GetPath()}.{key}.");

    internal static IEnumerable<JsonObject> Items(this JsonObject node, string key)
    {
        if (node[key] is null) yield break;
        foreach (var item in node[key]!.AsArray())
            yield return item?.AsObject() ?? throw new JsonException($"Null entry in {key}.");
    }
}
