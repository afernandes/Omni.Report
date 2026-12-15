using System.Text.Json;
using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal static class NativeExtensions
{
    internal static void Transform(JsonObject owner, bool writing)
    {
        if (!owner.TryGetPropertyValue("extensions", out var node)) return;
        if (node is not JsonObject extensions) throw new JsonException("Expected an extensions object.");
        if (writing && extensions.Count == 0)
        {
            owner.Remove("extensions");
            return;
        }
        foreach (var id in extensions.Select(pair => pair.Key).ToArray())
        {
            if (string.IsNullOrWhiteSpace(id)) throw new JsonException("Missing extension ID.");
            if (writing)
            {
                extensions[id] = JsonNode.Parse(extensions.RequiredText(id), documentOptions: new JsonDocumentOptions
                {
                    AllowDuplicateProperties = false
                }) as JsonObject ?? throw new JsonException($"Expected an object for extension '{id}'.");
            }
            else
            {
                extensions[id] = extensions[id]?.AsObject().ToJsonString()
                    ?? throw new JsonException($"Expected an object for extension '{id}'.");
            }
        }
    }
}
