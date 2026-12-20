using System.Text.Json;
using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal static class NativeBindings
{
    private static readonly string[] Paths =
    [
        "Visible", "Height", "BackgroundColor", "CanGrow", "CanShrink", "Angle", "Text",
        "Bounds.X", "Bounds.Y", "Bounds.Width", "Bounds.Height",
        "Style.ForeColor", "Style.BackgroundColor", "Style.Format", "Style.WordWrap",
        "Style.Font.Family", "Style.Font.Size", "Style.Font.Bold", "Style.Font.Italic",
        "Style.Font.Underline", "Style.Font.Strikeout"
    ];

    private static readonly (string Path, string[] Keys)[] TargetsByPath = Paths
        .Select(path => (path, path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName).ToArray()))
        .ToArray();

    // Leave inherited or component-specific values in the path map.
    internal static void Write(JsonObject node)
    {
        if (node.Take("propertyExpressions") is not JsonObject bindings) return;
        foreach (var (owner, key, path) in Targets(node))
        {
            if (!owner.ContainsKey(key) || !bindings.ContainsKey(path)) continue;
            owner[key] = new JsonObject { ["$expr"] = bindings.Take(path), ["$literal"] = owner.Take(key) };
        }
        if (bindings.Count > 0) node.Add("bindings", bindings);
    }

    internal static void Read(JsonObject node)
    {
        if (node.ContainsKey("propertyExpressions")) throw new JsonException("Use bindings for property paths.");
        var bindings = node.Take("bindings")?.AsObject() ?? new JsonObject();
        foreach (var (owner, key, path) in Targets(node))
        {
            if (owner[key] is not JsonObject value) continue;
            bindings.Add(path, value.RequiredText("$expr"));
            value.Remove("$expr");
            owner.Remove(key);
            if (value.Take("$literal") is { } literal) owner[key] = literal;
            else if (path == "Height" || path.StartsWith("Bounds.", StringComparison.Ordinal)) owner[key] = 0;
            if (value.Count != 0) throw new JsonException($"Unsupported binding for '{path}'.");
        }
        foreach (var binding in bindings) bindings.RequiredText(binding.Key);
        if (bindings.Count > 0) node.Add("propertyExpressions", bindings);
    }

    private static IEnumerable<(JsonObject Owner, string Key, string Path)> Targets(JsonObject node)
    {
        foreach (var (path, parts) in TargetsByPath)
        {
            JsonObject? owner = node;
            for (int index = 0; index < parts.Length - 1; index++)
            {
                owner = owner?[parts[index]] as JsonObject;
            }
            if (owner is not null) yield return (owner, parts[^1], path);
        }
    }
}
