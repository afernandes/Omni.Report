using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.Common;

namespace Reporting.Serialization.Internal;

internal static class ExtensionPayload
{
    internal static void Write(XElement owner, EquatableDictionary<string, string> values)
    {
        if (values.Count == 0) return;
        owner.Add(new XElement("Extensions", values.Select(pair =>
            new XElement("Extension", new XAttribute("Id", pair.Key), pair.Value))));
    }

    internal static EquatableDictionary<string, string> Read(XElement owner) =>
        new(owner.Element("Extensions")?.Elements("Extension")
            .ToDictionary(e => (string)e.Attribute("Id")!, e => e.Value) ?? []);

    internal static void Write(JsonObject owner, EquatableDictionary<string, string> values)
    {
        if (values.Count == 0) return;
        var extensions = new JsonObject();
        foreach (var pair in values) extensions.Add(pair.Key, pair.Value);
        owner["extensions"] = extensions;
    }

    internal static EquatableDictionary<string, string> Read(JsonObject owner) =>
        new(owner["extensions"]?.AsObject().ToDictionary(pair => pair.Key, pair => (string)pair.Value!) ?? []);
}
