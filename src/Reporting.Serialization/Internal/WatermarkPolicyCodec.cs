using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.Common;
using Reporting.Paper;
using Reporting.Serialization.Native;

namespace Reporting.Serialization.Internal;

internal static class WatermarkPolicyCodec
{
    private static readonly JsonSerializerOptions Options = NativeOptions.Create(Components.ReportComponentCatalog.Empty);

    internal static JsonNode WriteJson(WatermarkPolicy policy) => JsonSerializer.SerializeToNode(policy, Options)!;

    internal static WatermarkPolicy? ReadJson(JsonNode? node) => node?.Deserialize<WatermarkPolicy>(Options);

    internal static XElement WriteXml(WatermarkPolicy policy) => new("Watermarks",
        Optional("DefaultName", policy.DefaultName),
        policy.Marks.Select(mark => new XElement("Mark",
            new XAttribute("Name", mark.Name),
            Optional("EnabledExpression", mark.EnabledExpression),
            Optional("TextExpression", mark.TextExpression),
            Optional("ImageKeyExpression", mark.ImageKeyExpression),
            WatermarkXml.Write(mark.Appearance))),
        policy.Images.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
            new XElement("Resource", new XAttribute("Key", pair.Key),
                WatermarkXml.Write(new PageWatermark { Image = pair.Value }))),
        policy.Groups.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
            new XElement("Group", new XAttribute("Name", pair.Key), new XAttribute("Mark", pair.Value))),
        policy.Rules.Select(rule => new XElement("Rule", new XAttribute("Pages", rule.Pages.Selection),
            Optional("Name", rule.Name), Optional("Condition", rule.Condition))));

    internal static WatermarkPolicy? ReadXml(XElement? element)
    {
        if (element is null) return null;
        return new WatermarkPolicy
        {
            DefaultName = (string?)element.Attribute("DefaultName"),
            Marks = EquatableArray.From(element.Elements("Mark").Select(mark =>
                new NamedWatermark(Required(mark, "Name"), ReadAppearance(mark))
                {
                    EnabledExpression = (string?)mark.Attribute("EnabledExpression"),
                    TextExpression = (string?)mark.Attribute("TextExpression"),
                    ImageKeyExpression = (string?)mark.Attribute("ImageKeyExpression")
                })),
            Images = new(element.Elements("Resource").Select(resource =>
                KeyValuePair.Create(Required(resource, "Key"), ReadAppearance(resource).Image
                    ?? throw new FormatException("Missing watermark image.")))),
            Groups = new(element.Elements("Group").Select(group =>
                KeyValuePair.Create(Required(group, "Name"), Required(group, "Mark")))),
            Rules = EquatableArray.From(element.Elements("Rule").Select(rule =>
                new WatermarkRule(new WatermarkPages(Required(rule, "Pages")),
                    (string?)rule.Attribute("Name"), (string?)rule.Attribute("Condition"))))
        };
    }

    private static PageWatermark ReadAppearance(XElement element) =>
        WatermarkXml.Read(element.Element("Watermark")) ?? throw new FormatException("Missing watermark appearance.");

    private static string Required(XElement item, string attribute) =>
        (string?)item.Attribute(attribute) ?? throw new FormatException($"Missing {item.Name}.{attribute}.");

    private static XAttribute? Optional(string name, string? value) => value is null ? null : new XAttribute(name, value);
}
