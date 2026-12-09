using System.Xml.Linq;

namespace Reporting.Viewer.Blazor;

internal static class InlineSvg
{
    // Fragment identifiers in inline SVG share the host document's namespace.
    internal static string ScopeIds(string markup, string prefix)
    {
        if (!markup.Contains(" id=\"", StringComparison.Ordinal)) return markup;

        var svg = XElement.Parse(markup, LoadOptions.PreserveWhitespace);
        foreach (var attribute in svg.DescendantsAndSelf().Attributes())
        {
            var value = attribute.Value;
            if (attribute.Name == "id")
            {
                attribute.Value = prefix + value;
            }
            else if (attribute.Name.LocalName == "href" && value.StartsWith('#'))
            {
                attribute.Value = "#" + prefix + value[1..];
            }
            else if (value.StartsWith("url(#", StringComparison.Ordinal))
            {
                attribute.Value = "url(#" + prefix + value[5..];
            }
        }
        return svg.ToString(SaveOptions.DisableFormatting);
    }
}
