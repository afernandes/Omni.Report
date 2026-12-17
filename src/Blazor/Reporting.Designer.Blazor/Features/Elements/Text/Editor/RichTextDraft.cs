using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

/// <summary>Maps editable values to native runs while retaining unrelated source metadata.</summary>
internal sealed class RichTextDraft
{
    private readonly List<TextRun> _sources = [];
    private readonly ExpressionCompiler _compiler = new();
    internal RichParagraph[] Blocks { get; }

    internal RichTextDraft(TextBoxElement box)
    {
        if (box.Paragraphs.Count > 0)
        {
            Blocks = box.Paragraphs.Select(p => new RichParagraph(p.Runs.SelectMany(Read).ToArray(),
                p.HorizontalAlignment?.ToString(), p.FirstLineIndent.ToMm(), p.SpaceBefore.ToMm(),
                p.SpaceAfter.ToMm(), p.LineSpacing.ToMm(), p.ListMarker)).ToArray();
        }
        else
        {
            Blocks = [new RichParagraph(box.TextRuns.Count > 0 ? box.TextRuns.SelectMany(Read).ToArray()
                : Read(new TextRun(box.Expression)).ToArray())];
        }
    }

    private IEnumerable<RichRun> Read(TextRun run)
    {
        var font = run.Style?.Font;
        var style = new RichStyle(font?.Family, font?.Size, (int?)font?.Style, (int)run.AddStyle,
            (int)run.RemoveStyle, run.Style?.ForeColor?.ToDefinition(), run.Style?.BackgroundColor?.ToDefinition(),
            run.PropertyExpressions.Count == 0 ? null : new(run.PropertyExpressions), RichAction.From(run.Action), run.Bookmark);
        int source = _sources.Count;
        _sources.Add(run);
        RichRun Part(string value, bool expression, string? format = null) =>
            new(source, value, expression, format ?? (expression ? run.Style?.Format : null), style);

        if (run.Kind != TextRunKind.Template) return [Part(run.Value, run.Kind == TextRunKind.Expression)];
        if (run.Value.Length == 0) return [];
        var parts = new List<RichRun>();
        int cursor = 0;
        void Literal(string value)
        {
            if (value.Length > 0) parts.Add(Part(value.Replace("{{", "{").Replace("}}", "}"), false));
        }
        try
        {
            TemplateRenderer.VisitPlaceholders(run.Value, (start, length, format) =>
            {
                if (start > 0) Literal(run.Value[cursor..(start - 1)]);
                parts.Add(Part(run.Value.Substring(start, length), true, format));
                cursor = start + length + (format is null ? 0 : format.Length + 1) + (start > 0 ? 1 : 0);
            });
            if (cursor == 0 && !run.Value.Contains('{') && !run.Value.Contains('}'))
            {
                _compiler.Compile(run.Value);
                return [Part(run.Value, true)];
            }
            Literal(run.Value[cursor..]);
            return parts;
        }
        catch (Exception error) when (error is ExpressionParseException or TemplateSyntaxException)
        {
            return [Part(run.Value, false)];
        }
    }

    internal TextParagraph[] Build(RichParagraph[] blocks, Font basis)
    {
        if (blocks.Length == 0) throw new InvalidDataException();
        return blocks.Select(p => new TextParagraph(new(p.Runs.Select(run => BuildRun(run, basis))),
            Enum.TryParse<HorizontalAlignment>(p.Align, out var alignment) && Enum.IsDefined(alignment) ? alignment : null,
            Unit.FromMm(p.Indent), Unit.FromMm(p.Before), Unit.FromMm(p.After), Unit.FromMm(p.Spacing), p.Marker)).ToArray();
    }

    private TextRun BuildRun(RichRun run, Font basis)
    {
        var original = run.Source >= 0 && run.Source < _sources.Count ? _sources[run.Source] : null;
        var data = run.Style;
        var font = data.Family is null && data.Size is null && data.Flags is null ? null :
            new Font(data.Family ?? basis.Family, data.Size ?? basis.Size, (FontStyle)(data.Flags ?? (int)basis.Style));
        var style = (original?.Style ?? Style.Default) with
        {
            Font = font,
            ForeColor = data.Fg is null ? null : Color.FromHex(data.Fg),
            BackgroundColor = data.Bg is null ? null : Color.FromHex(data.Bg),
            Format = run.Expression ? run.Format : null
        };
        return new TextRun(run.Value, style == Style.Default ? null : style, data.Action?.Build())
        {
            Kind = run.Expression ? TextRunKind.Expression : TextRunKind.Literal,
            Bookmark = string.IsNullOrWhiteSpace(data.Bookmark) ? null : data.Bookmark,
            PropertyExpressions = new(data.Bindings ?? []),
            AddStyle = (FontStyle)data.Added,
            RemoveStyle = (FontStyle)data.Removed
        };
    }
}
