using System.Text.Json.Nodes;

namespace Reporting.Serialization.Internal;

internal static class RepJsonArrays
{
    internal static T[] ReadArray<T>(JsonObject root, string name, Func<JsonNode, T> map)
    {
        if (root[name] is not JsonArray arr)
        {
            return Array.Empty<T>();
        }
        var list = new List<T>(arr.Count);
        foreach (var node in arr)
        {
            if (node is null)
            {
                continue;
            }
            list.Add(map(node));
        }
        return [.. list];
    }
}
