using System.Xml.Linq;

namespace Reporting.Serialization.Internal;

internal static class RdlXml
{
    internal static XElement? El(XElement? parent, string name)
        => parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);

    internal static string? Val(XElement? parent, string name) => El(parent, name)?.Value;

    // RDL 2016 nests the value under Paragraphs/Paragraph/TextRuns/TextRun/Value; RDL 2008 uses a direct
    // <Value>. Returns the first value found.
    internal static string? TextboxValue(XElement? textbox)
    {
        if (textbox is null)
        {
            return null;
        }
        var run = El(El(El(El(textbox, "Paragraphs"), "Paragraph"), "TextRuns"), "TextRun");
        return Val(run, "Value") ?? Val(textbox, "Value");
    }

    internal static XElement? FirstTextbox(XElement? scope)
        => scope?.Descendants().FirstOrDefault(e => e.Name.LocalName == "Textbox");
}
