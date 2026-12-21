using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal sealed partial class TextElementRenderer
{
    internal IReadOnlyDictionary<string, Style>? NamedStyles { get; init; }

    private readonly TextComposer _composer = new(measurer);

    // Per band occurrence. A growing cell can be measured before pagination and again for a page slice.
    private readonly Dictionary<(string Table, int Row, int Column, int Record, int Page),
        (TextBoxElement Box, TextStyle Style, Unit Width, string? Format, DrawTextPrimitive Block)> _cells = new();

    internal static void ValidateRotation(ReportElement element)
    {
        if (element is IRotationTarget caption && caption.GetRotationError() is { } reason)
        {
            throw new LayoutExpressionValidationException(new LayoutExpressionDiagnostic(
                (element.Name ?? element.Id) + ".Angle", Reporting.Metadata.ReportEvaluationPhase.Layout,
                "InvalidRotation", [reason]));
        }
    }

    internal void BeginBand() => _cells.Clear();

    internal DrawTextPrimitive ComposeCell(string table, TablixCell cell, int record, TextBoxElement box,
        DrawTextPrimitive target, IReportExpressionContext context, string? format, bool measuring)
    {
        if (box.Angle != 0)
        {
            ValidateRotation(box);
            target = target with { Style = target.Style with { Angle = box.Angle } };
        }
        if (!box.CanGrow) return Compose(box, target, context, format, resize: false);
        var key = (table, cell.RowIndex, cell.ColumnIndex, record, context.PageNumber);
        if (!_cells.TryGetValue(key, out var entry) || entry.Box != box || entry.Style != target.Style ||
            entry.Width != target.Bounds.Width || entry.Format != format)
        {
            var natural = Compose(box, target with { Bounds = target.Bounds with { Height = Unit.Zero } },
                context, format, resize: true);
            entry = (box, target.Style, target.Bounds.Width, format, natural);
            _cells[key] = entry;
        }
        if (measuring) return entry.Block;
        return Position(target with
        {
            Text = entry.Block.Text,
            SemanticValue = entry.Block.SemanticValue,
            ValueFormat = entry.Block.ValueFormat,
            ValueCultureName = entry.Block.ValueCultureName,
            Navigation = entry.Block.Navigation,
            Lines = entry.Block.Lines
        }, entry.Block.Bounds.Height);
    }

    internal static bool IsFormatted(TextBoxElement box) =>
        box.Paragraphs.Count > 0 || box.TextRuns.Count > 0 || box.CanBreak;

    internal DrawTextPrimitive Compose(TextBoxElement box, DrawTextPrimitive target,
        IReportExpressionContext context, string? format, bool resize)
    {
        object? scalar = null;
        string? scalarFormat = null;
        var basis = target.Style.Angle == 0 ? target.Style : target.Style with { Angle = 0 };
        var navigation = new List<InlineNavigation>();
        InlineText Resolve(TextRun run)
        {
            if (run.Style?.BasedOn is not null)
                run = run with { Style = StyleResolver.WithNamedBase(run.Style, NamedStyles) };
            var style = ResolveStyle(run, basis, context);
            var displayFormat = Bound(run, "Style.Format", run.Style?.Format ?? format, context);
            string value;
            if (run.Kind == TextRunKind.Literal)
            {
                value = run.Value;
            }
            else if (run.Kind == TextRunKind.Expression)
            {
                scalarFormat = displayFormat;
                scalar = evaluator.Evaluate(run.Value, context);
                value = ValueFormatter.Format(scalar, displayFormat, context.Culture);
            }
            else if (run.Value.AsSpan().Trim().Length == run.Value.Length &&
                TemplateRenderer.TryGetSingleValue(run.Value, out var inner, out var inlineFormat))
            {
                scalarFormat = inlineFormat ?? displayFormat;
                scalar = evaluator.Evaluate(inner, context);
                value = ValueFormatter.Format(scalar, inlineFormat ?? displayFormat, context.Culture);
            }
            else
            {
                if (TemplateRenderer.HasPlaceholders(run.Value))
                {
                    value = templates.Render(run.Value, context);
                }
                else
                {
                    var resolved = ResolveTextBoxValue(box with { Expression = run.Value }, context, displayFormat);
                    scalar = resolved.Value;
                    scalarFormat = resolved.Format;
                    value = resolved.Text;
                }
            }
            var span = new InlineText(value, style, Bound(run, "Style.BackgroundColor", run.Style?.BackgroundColor, context));
            if (ResolveNavigation(run, context) is not { } targetAction) return span;
            navigation.Add(targetAction);
            return span with { NavigationId = navigation.Count };
        }

        IEnumerable<ResolvedParagraph> ResolveParagraphs()
        {
            if (box.Paragraphs.Count != 0)
            {
                foreach (var paragraph in box.Paragraphs)
                {
                    yield return new ResolvedParagraph(paragraph.Runs.Select(Resolve).ToArray(),
                        paragraph.HorizontalAlignment ?? basis.HorizontalAlignment, paragraph.FirstLineIndent,
                        paragraph.SpaceBefore, paragraph.SpaceAfter, paragraph.LineSpacing, paragraph.ListMarker);
                }
            }
            else if (box.TextRuns.Count > 0)
            {
                yield return new ResolvedParagraph(box.TextRuns.Select(Resolve).ToArray(), basis.HorizontalAlignment);
            }
            else
            {
                var resolved = ResolveTextBoxValue(box, context, format);
                scalar = resolved.Value;
                scalarFormat = resolved.Format;
                yield return new ResolvedParagraph([new InlineText(resolved.Text, basis)], basis.HorizontalAlignment);
            }
        }

        var local = TextRotation.GetLocalBounds(target.Bounds, target.Style.Angle);
        var result = _composer.Compose(ResolveParagraphs(), local.Width, basis);
        var height = target.Bounds.Height;
        if (resize && (box.CanGrow && result.Height > height || box.CanShrink && result.Height < height))
        {
            height = result.Height;
        }
        bool single = box.Paragraphs.Count == 0 ? box.TextRuns.Count <= 1 :
            box.Paragraphs.Count == 1 && box.Paragraphs[0].Runs.Count == 1 && string.IsNullOrEmpty(box.Paragraphs[0].ListMarker);
        return Position(target with
        {
            Text = result.Text,
            Navigation = navigation.Count == 0 ? default : new(navigation),
            Lines = result.Lines,
            Bounds = target.Bounds with { Height = height },
            ValueFormat = single ? scalarFormat : null,
            ValueCultureName = single && scalarFormat is not null ? context.Culture.Name : null,
            SemanticValue = single && scalar is (string or char or bool or byte or sbyte or short or ushort or int
                or uint or long or ulong or float or double or decimal or DateTime or DateTimeOffset or Guid) ? scalar : null
        }, result.Height);
    }

    private static DrawTextPrimitive Position(DrawTextPrimitive block, Unit naturalHeight)
    {
        var content = new ComposedText(block.Text, naturalHeight, block.Lines);
        var localHeight = TextRotation.GetLocalBounds(block.Bounds, block.Style.Angle).Height;
        return block with { Lines = content.PositionLines(localHeight, block.Style.VerticalAlignment) };
    }
}
