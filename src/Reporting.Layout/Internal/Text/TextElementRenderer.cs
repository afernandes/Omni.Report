using System.Collections.Concurrent;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal sealed class TextElementRenderer(ExpressionEvaluator evaluator, TemplateRenderer templates, ITextMeasurer measurer)
{
    private readonly ConcurrentDictionary<string, bool> _knownLiteral = new(StringComparer.Ordinal);

    internal string ResolveText(string expression, IReportExpressionContext ctx, string? elementFormat = null)
    {
        // SSRS-style Format property: when the element carries a Format and the expression is a single
        // bare value — "{Fields.Price}" or a lone expression — with no inline ":format", evaluate it to a
        // typed value and apply that Format. This is why "{Fields.Price}" + Format "Currency" now formats as
        // currency without needing the inline "{Fields.Price:C}". An inline format always wins.
        if (!string.IsNullOrEmpty(elementFormat))
        {
            var single = TemplateRenderer.TryGetSingleExpression(expression, out var inner) ? inner
                : !TemplateRenderer.HasPlaceholders(expression) && !_knownLiteral.ContainsKey(expression) ? expression
                : null;
            if (single is not null)
            {
                try
                {
                    var v = evaluator.Evaluate(single, ctx);
                    return ValueFormatter.Format(v, elementFormat, ctx.Culture);
                }
                catch (ExpressionParseException)
                {
                    _knownLiteral[expression] = true;
                    return expression;
                }
            }
        }
        if (TemplateRenderer.HasPlaceholders(expression))
        {
            return templates.Render(expression, ctx);
        }
        // Strings without any "{}" placeholder fall back to a literal label if they don't parse
        // as NCalc — this lets users write `.Text("Sales report")` without quoting.
        if (_knownLiteral.TryGetValue(expression, out _))
        {
            return expression;
        }
        try
        {
            var value = evaluator.Evaluate(expression, ctx);
            return value is null ? string.Empty : Convert.ToString(value, ctx.Culture) ?? string.Empty;
        }
        catch (ExpressionParseException)
        {
            _knownLiteral[expression] = true;
            return expression;
        }
    }

    /// <summary>Resolves a TextBox's display text. Multi-run (RDL F1.8): resolve each run's value and
    /// concatenate, drawn with the TextBox's Style (per-run style/action round-trips in the model but the
    /// mixed-font drawing path is a follow-up — single-style for now). Format's single-expression shortcut
    /// doesn't apply to a concatenation, so runs resolve without it. Empty runs → the legacy single
    /// <see cref="TextBoxElement.Expression"/> path. Used by both render and measurement so the two
    /// never diverge (a divergence would crash on / mis-measure a multi-run textbox).</summary>
    internal string ResolveTextBoxText(TextBoxElement tb, IReportExpressionContext ctx, string? elementFormat)
        => tb.TextRuns.Count > 0
            ? string.Concat(tb.TextRuns.Select(r => ResolveText(r.Value, ctx)))
            : ResolveText(tb.Expression, ctx, elementFormat);

    internal (string Text, object? Value) ResolveTextBoxValue(TextBoxElement box, IReportExpressionContext ctx, string? format)
    {
        if (box.TextRuns.Count > 0) return (ResolveTextBoxText(box, ctx, format), null);
        var expression = box.Expression;
        if (TemplateRenderer.TryGetSingleValue(expression, out var single, out var inlineFormat))
        {
            var value = evaluator.Evaluate(single, ctx);
            return (ValueFormatter.Format(value, inlineFormat ?? format, ctx.Culture), value);
        }
        if (!TemplateRenderer.HasPlaceholders(expression))
        {
            try
            {
                var value = evaluator.Evaluate(expression, ctx);
                return (ValueFormatter.Format(value, format, ctx.Culture), value);
            }
            catch (ExpressionParseException) { return (expression, expression); }
        }
        return (ResolveTextBoxText(box, ctx, format), null);
    }

    internal static TextStyle BuildTextStyle(Style style)
        => new(
            style.Font ?? Font.Default,
            style.ForeColor ?? Color.Black,
            style.HorizontalAlignment,
            style.VerticalAlignment,
            style.WordWrap,
            style.Padding ?? Thickness.Zero);

    internal Unit MeasureHeight(string text, Rectangle bounds, TextStyle style, bool canGrow, bool canShrink)
    {
        if (!canGrow && !canShrink) return bounds.Height;
        var height = measurer.Measure(text, style, bounds.Width).Height;
        return (canGrow && height > bounds.Height) || (canShrink && height < bounds.Height)
            ? height : bounds.Height;
    }

    internal DrawTextPrimitive EmitText(string text, Rectangle bounds, TextStyle style, string? id,
        bool canGrow = false, bool canShrink = false)
        => new()
        {
            Bounds = bounds with { Height = MeasureHeight(text, bounds, style, canGrow, canShrink) },
            Text = text,
            Style = style,
            SourceElementId = id
        };
}
