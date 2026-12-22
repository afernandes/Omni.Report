using System.Xml.Linq;

namespace Reporting.Tests;

internal static class SvgComparison
{
    // Skia allocates IDs across renders. Rename definitions and their references together,
    // preserving order, clip geometry and the identity of every referenced resource.
    internal static string Normalize(string markup)
    {
        var document = XDocument.Parse(markup, LoadOptions.PreserveWhitespace);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in document.Descendants().Attributes("id"))
        {
            string key = $"resource-{names.Count}";
            names.Add(id.Value, key);
            id.Value = key;
        }
        foreach (var attribute in document.Descendants().Attributes())
        {
            string value = attribute.Value;
            if (value.StartsWith("url(#", StringComparison.Ordinal) && value.EndsWith(')'))
            {
                attribute.Value = $"url(#{names[value[5..^1]]})";
            }
            else if (attribute.Name.LocalName == "href" && value.StartsWith('#') &&
                names.TryGetValue(value[1..], out var target))
            {
                attribute.Value = "#" + target;
            }
        }
        return document.ToString(SaveOptions.DisableFormatting);
    }
}
