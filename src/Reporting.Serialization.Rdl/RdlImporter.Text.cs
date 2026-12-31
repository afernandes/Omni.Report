using System.Xml.Linq;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Serialization.Internal;
using Reporting.Styling;
using static Reporting.Serialization.Internal.RdlXml;

namespace Reporting.Serialization;

public sealed partial class RdlImporter
{
    private ReportElement? ReadCellText(XElement? box, Rectangle bounds)
    {
        if (box is null || string.IsNullOrEmpty(TextboxValue(box)) &&
            !box.Descendants().Where(e => e.Name.LocalName == "TextRun").Skip(1).Any())
        {
            return null;
        }
        return TextItem(box, bounds) with { Style = ReadStyle(box) ?? Style.Default };
    }

    private TextElement TextItem(XElement item, Rectangle bounds)
    {
        var text = ReadTextContent(item, bounds);
        var mode = Val(El(item, "Style"), "WritingMode");
        if (mode is null or "Horizontal" or "lr-tb") return text;

        var rotated = text with
        {
            Angle = mode switch
            {
                "Vertical" or "tb-rl" => 90,
                "Rotate270" => 270,
                _ => 0
            }
        };
        if (rotated.Angle == 0 || rotated.GetRotationError() != null)
        {
            _warnings.Add($"RDL_TEXT_ANGLE: Cannot preserve WritingMode '{mode}' for this text box.");
            return text;
        }
        return rotated;
    }

    private TextElement ReadTextContent(XElement item, Rectangle bounds)
    {
        var paragraphs = new List<TextParagraph>();
        int number = 0;
        foreach (var node in El(item, "Paragraphs")?.Elements().Where(e => e.Name.LocalName == "Paragraph") ?? [])
        {
            var runs = new List<TextRun>();
            foreach (var run in El(node, "TextRuns")?.Elements().Where(e => e.Name.LocalName == "TextRun") ?? [])
            {
                runs.Add(ReadInlineRun(item, run));
            }

            string? list = Val(node, "ListStyle");
            number = list == "Numbered" ? number + 1 : 0;
            var marker = list switch { "Bulleted" => "•", "Numbered" => $"{number}.", _ => null };
            if (list == "Numbered" || Val(node, "ListLevel") is not (null or "1" or "0"))
                _warnings.Add("RDL list numbering or nesting was converted to simple paragraph markers.");
            var align = Val(El(node, "Style"), "TextAlign");
            if (align is not (null or "General" or "Left" or "Center" or "Right"))
                _warnings.Add($"Unsupported RDL paragraph alignment '{align}'.");
            if (El(El(node, "Style"), "LineHeight") is not null)
                _warnings.Add("RDL absolute LineHeight cannot be converted to extra line spacing.");
            var left = ParagraphSize(node, "LeftIndent");
            var right = ParagraphSize(node, "RightIndent");
            if (left != Unit.Zero || right != Unit.Zero)
                _warnings.Add("RDL left and right paragraph margins are not supported.");
            paragraphs.Add(new TextParagraph(new(runs),
                align is "Left" or "Center" or "Right" ? ParseHAlign(align) : null,
                ParagraphSize(node, "HangingIndent"), ParagraphSize(node, "SpaceBefore"),
                ParagraphSize(node, "SpaceAfter"), ListMarker: marker));
        }

        bool structured = paragraphs.Count > 1 || paragraphs.Count == 1 && paragraphs[0] != new TextParagraph(paragraphs[0].Runs);
        var single = paragraphs.Count == 1 ? paragraphs[0].Runs : default;
        bool grow = ParseBool(Val(item, "CanGrow"));
        bool shrink = ParseBool(Val(item, "CanShrink"));
        if (!structured && single.Count <= 1 && (single.Count == 0 || single[0] is { Style: null, Action: null }))
        {
            string raw = TextboxValue(item) ?? string.Empty;
            if (!RdlExpression.IsExpression(raw) && !grow && !shrink && !raw.Contains('{'))
                return new LabelElement { Text = raw, Bounds = bounds };
            if (RdlExpression.IsExpression(raw) && (single.Count == 0 || single[0].Kind == TextRunKind.Expression))
            {
                return new TextBoxElement
                {
                    Expression = RdlExpression.Convert(raw),
                    Bounds = bounds,
                    CanGrow = grow,
                    CanShrink = shrink
                };
            }
        }

        if (paragraphs.Count == 0)
        {
            var literal = new TextRun(Val(item, "Value") ?? string.Empty) { Kind = TextRunKind.Literal };
            paragraphs.Add(new TextParagraph(new([literal])));
            single = paragraphs[0].Runs;
        }
        string fallback = string.Join("\n", paragraphs.Select(p => string.Concat(p.Runs.Select(r =>
            r.Kind == TextRunKind.Expression ? "{" + r.Value + "}" : EscapeBraces(r.Value)))));
        return new TextBoxElement
        {
            Expression = fallback,
            Bounds = bounds,
            CanGrow = grow,
            CanShrink = shrink,
            Paragraphs = structured ? new(paragraphs) : default,
            TextRuns = structured ? default : single
        };
    }

    private Unit ParagraphSize(XElement node, string name)
    {
        var value = Val(node, name);
        if (value is null) return Unit.Zero;
        if (ParseSize(value) is { } size) return size;
        _warnings.Add($"Cannot convert RDL paragraph {name} '{value}'.");
        return Unit.Zero;
    }

    private TextRun ReadInlineRun(XElement item, XElement run)
    {
        var raw = Val(run, "Value") ?? string.Empty;
        bool expression = RdlExpression.IsExpression(raw);
        if (raw.StartsWith("=\"=", StringComparison.Ordinal) && raw.EndsWith('"') &&
            !raw[2..^1].Replace("\"\"", "").Contains('"'))
        {
            raw = raw[2..^1].Replace("\"\"", "\"");
            expression = false;
        }
        if (string.Equals(Val(run, "MarkupType"), "HTML", StringComparison.OrdinalIgnoreCase))
            _warnings.Add($"Textbox '{item.Attribute("Name")?.Value}': TextRun MarkupType=HTML imported as plain text.");
        var actions = El(El(run, "ActionInfo"), "Actions");
        var action = ReadAction(El(actions, "Action"));
        if (actions is not null && (action is null || actions.Elements().Skip(1).Any()))
            _warnings.Add("An unsupported or additional inline action was omitted.");
        return new TextRun(expression ? RdlExpression.Convert(raw) : raw, ReadStyle(run), action)
        {
            Kind = expression ? TextRunKind.Expression : TextRunKind.Literal
        };
    }
}
