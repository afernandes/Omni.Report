using System.Xml.Linq;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Serialization.Internal;

internal static partial class RdlWriter
{
    private static XElement WriteTextBox(TextBoxElement tb, List<string> warnings)
    {
        if (tb.CanBreak) warnings.Add($"Text box '{tb.Id}': RDL cannot preserve CanBreak.");
        var paragraphs = new XElement(Rdl + "Paragraphs");
        if (tb.Paragraphs.Count > 0)
        {
            foreach (var paragraph in tb.Paragraphs)
            {
                paragraphs.Add(WriteParagraph(paragraph, tb, warnings));
            }
        }
        else if (tb.TextRuns.Count > 0)
        {
            paragraphs.Add(WriteParagraph(new TextParagraph(tb.TextRuns), tb, warnings));
        }
        else
        {
            paragraphs.Add(new XElement(Rdl + "Paragraph", new XElement(Rdl + "TextRuns", TextRunValue(ValueOf(tb.Expression)))));
        }
        var box = new XElement(Rdl + "Textbox", paragraphs);
        if (tb.CanGrow) box.Add(new XElement(Rdl + "CanGrow", "true"));
        if (tb.CanShrink) box.Add(new XElement(Rdl + "CanShrink", "true"));
        return box;
    }

    private static XElement WriteParagraph(TextParagraph paragraph, TextBoxElement box, List<string> warnings)
    {
        var runs = new XElement(Rdl + "TextRuns");
        var node = new XElement(Rdl + "Paragraph", runs);
        if (paragraph.HorizontalAlignment is { } alignment)
        {
            if (alignment == HorizontalAlignment.Justify)
                warnings.Add($"Text box '{box.Id}': RDL does not support justified text.");
            else
                node.Add(new XElement(Rdl + "Style", new XElement(Rdl + "TextAlign", alignment)));
        }
        if (paragraph.SpaceBefore != Unit.Zero) node.Add(new XElement(Rdl + "SpaceBefore", Size(paragraph.SpaceBefore)));
        if (paragraph.SpaceAfter != Unit.Zero) node.Add(new XElement(Rdl + "SpaceAfter", Size(paragraph.SpaceAfter)));
        if (paragraph.FirstLineIndent != Unit.Zero) node.Add(new XElement(Rdl + "HangingIndent", Size(paragraph.FirstLineIndent)));
        if (paragraph.LineSpacing != Unit.Zero)
            warnings.Add($"Text box '{box.Id}': additional LineSpacing has no equivalent absolute RDL line height.");
        if (paragraph.ListMarker == "•")
        {
            node.Add(new XElement(Rdl + "ListStyle", "Bulleted"), new XElement(Rdl + "ListLevel", 1));
        }
        else if (!string.IsNullOrEmpty(paragraph.ListMarker))
        {
            warnings.Add($"Text box '{box.Id}': custom list marker exported as literal text.");
            runs.Add(TextRunValue(LiteralValue(paragraph.ListMarker + " ")));
        }
        foreach (var run in paragraph.Runs)
        {
            foreach (var part in ExpandRun(run, warnings)) runs.Add(WriteRun(part, box, warnings));
        }
        if (!runs.HasElements) runs.Add(TextRunValue(string.Empty));
        return node;
    }

    private static string LiteralValue(string value) =>
        value.StartsWith('=') ? "=\"" + value.Replace("\"", "\"\"") + "\"" : value;

    private static XElement WriteRun(TextRun run, TextBoxElement box, List<string> warnings)
    {
        if (run.PropertyExpressions.Count > 0 || run.Bookmark is not null)
        {
            warnings.Add($"Text box '{box.Id}': inline bindings and bookmarks require the native format.");
        }
        var node = TextRunValue(run.Kind == TextRunKind.Literal ? LiteralValue(run.Value) : ValueOf(run.Value));
        var style = run.Style ?? Style.Default;
        if (run.AddStyle != default || run.RemoveStyle != default)
        {
            var font = style.Font ?? box.Style.Font ?? Font.Default;
            style = style with { Font = font.WithStyle((font.Style | run.AddStyle) & ~run.RemoveStyle) };
            if (box.Style.BasedOn is not null || box.ConditionalFormats.Count > 0 || box.PropertyExpressions.Count > 0)
                warnings.Add($"Text box '{box.Id}': relative font flags use the static base font in RDL.");
        }
        if (style.Font?.Style.HasFlag(FontStyle.Underline | FontStyle.Strikeout) == true)
            warnings.Add($"Text box '{box.Id}': RDL cannot combine underline and strikeout.");
        node.Add(StyleElement(style, warnings));
        if (WriteAction(run.Action) is { } action)
        {
            var destination = run.Action!.Hyperlink ?? run.Action.BookmarkId;
            if (destination is not null && (Uri.TryCreate(destination, UriKind.Absolute, out _) ||
                run.Action.Kind == ActionKind.BookmarkLink && !destination.Contains('.') && !destination.Contains('(')))
            {
                action.Elements().Single().Value = LiteralValue(destination);
            }
            node.Add(new XElement(Rdl + "ActionInfo", new XElement(Rdl + "Actions", action)));
        }
        else if (run.Action is not null)
        {
            warnings.Add($"Text box '{box.Id}': unsupported inline action '{run.Action.Kind}'.");
        }
        return node;
    }

    // Convert simple report placeholders into separate RDL values. Preserve unsupported markup literally.
    private static IEnumerable<TextRun> ExpandRun(TextRun run, List<string> warnings)
    {
        if (run.Kind != TextRunKind.Template || !run.Value.Contains('{'))
        {
            yield return run;
            yield break;
        }
        string text = run.Value;
        int start = 0;
        while (start < text.Length)
        {
            int open = text.IndexOf('{', start);
            if (open < 0)
            {
                yield return run with { Kind = TextRunKind.Literal, Value = text[start..] };
                yield break;
            }
            int end = text.IndexOf('}', open + 1);
            if (end <= open + 1 || text.AsSpan(open + 1, end - open - 1).ContainsAny('{', '\'', '"'))
            {
                warnings.Add("Complex inline template exported as literal text. Use explicit expression runs.");
                yield return run with { Kind = TextRunKind.Literal, Value = text[start..] };
                yield break;
            }
            if (open > start) yield return run with { Kind = TextRunKind.Literal, Value = text[start..open] };
            var parts = text[(open + 1)..end].Split(':', 2);
            yield return run with
            {
                Kind = TextRunKind.Expression,
                Value = parts[0].Trim(),
                Style = parts.Length == 1 ? run.Style : (run.Style ?? Style.Default) with { Format = parts[1] }
            };
            start = end + 1;
        }
    }
}
