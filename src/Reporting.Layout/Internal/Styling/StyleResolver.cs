using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

/// <summary>
/// Resolves an element's effective <see cref="Style"/> by overlaying each matching conditional format,
/// in declaration order. Shared by every renderer so conditional formatting behaves identically across
/// band elements, Tablix cells, and any future value-displaying component — instead of each renderer
/// re-implementing (and diverging on) the merge semantics.
/// </summary>
internal static class StyleResolver
{
    /// <summary>The element's effective <see cref="Style"/>: its named-style base (<see cref="Style.BasedOn"/>,
    /// looked up in <paramref name="namedStyles"/>) overlaid by the element's inline style, then by every matching
    /// conditional format in declaration order. <paramref name="namedStyles"/> should be the FLATTENED table from
    /// <see cref="FlattenNamedStyles"/> (BasedOn chains already resolved); null = no named styles.</summary>
    public static Style Resolve(ReportElement element, ExpressionEvaluator evaluator, IReportExpressionContext ctx,
        IReadOnlyDictionary<string, Style>? namedStyles = null, StyleCompositionCache? cache = null)
    {
        return ResolveRules(element.ConditionalFormats.Count == 0 ? element.Style : Declaration(element), element.ConditionalFormats, evaluator, ctx, namedStyles, cache: cache);
    }

    internal static Style Declaration(ReportElement element)
    {
        var fill = element switch
        {
            RectangleElement rectangle => rectangle.FillColor,
            EllipseElement ellipse => ellipse.FillColor,
            _ => null
        };
        return fill is null ? element.Style : element.Style with { BackgroundColor = fill };
    }

    internal static Style ResolveRules<TRules>(Style declaration, TRules rules,
        ExpressionEvaluator evaluator, IReportExpressionContext ctx, IReadOnlyDictionary<string, Style>? namedStyles,
        List<int>? matches = null, Dictionary<string, int>? winners = null, StyleCompositionCache? cache = null) where TRules : IReadOnlyList<ConditionalFormat>
    {
        var style = WithNamedBase(declaration, namedStyles, cache);
        for (int index = 0; index < rules.Count; index++)
        {
            var cf = rules[index];
            if (cf.Enabled && evaluator.Evaluate<bool>(cf.Condition, ctx))
            {
                var overlay = WithNamedBase(cf.Style, namedStyles, cache);
                style = cache?.Merge(style, overlay) ?? Merge(style, overlay);
                if (winners is not null) RuleDiagnostics.Record(winners, overlay, index);
                matches?.Add(index);
                if (cf.StopIfTrue) break;
            }
        }
        return style;
    }

    /// <summary>A style with its named base (<see cref="Style.BasedOn"/>) applied — but WITHOUT conditional formats.
    /// For contexts that have no per-row data context, e.g. matrix aggregate cells, where evaluating a CF would be
    /// against the wrong scope. <paramref name="namedStyles"/> is the flattened table (see <see cref="FlattenNamedStyles"/>).</summary>
    public static Style WithNamedBase(Style style, IReadOnlyDictionary<string, Style>? namedStyles, StyleCompositionCache? cache = null)
        => style.BasedOn is { } name && namedStyles is not null && namedStyles.TryGetValue(name, out var baseStyle)
            ? cache?.Merge(baseStyle, style) ?? Merge(baseStyle, style)
            : style;

    /// <summary>Pre-resolves every named style's <see cref="Style.BasedOn"/> chain ONCE (cycle-guarded) so the
    /// per-element/per-row lookup in <see cref="Resolve"/> is a single O(1) merge. The named base is independent of
    /// row data, so this runs once per paginate.</summary>
    public static Dictionary<string, Style> FlattenNamedStyles(IReadOnlyDictionary<string, Style> table, Action<string>? reportCycle = null)
    {
        var flat = new Dictionary<string, Style>(table.Count, StringComparer.Ordinal);
        var path = new List<string>();
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in table.Keys)
        {
            if (flat.ContainsKey(name)) continue;
            string? current = name;
            while (current is not null && !flat.ContainsKey(current) && table.TryGetValue(current, out var declaration))
            {
                if (!visiting.Add(current))
                {
                    // Rotate the cycle without changing edge direction. Dictionary enumeration is unordered.
                    int first = path.IndexOf(current);
                    var cycle = path.GetRange(first, path.Count - first);
                    int start = cycle.IndexOf(cycle.Min(StringComparer.Ordinal)!);
                    var ordered = cycle.Skip(start).Concat(cycle.Take(start)).Append(cycle[start]);
                    var message = $"Named style cycle: {string.Join(" -> ", ordered)}.";
                    if (reportCycle is null) throw new InvalidOperationException(message);
                    reportCycle(message);
                    current = null;
                    break;
                }
                path.Add(current);
                current = declaration.BasedOn;
            }

            var parent = current is not null && flat.TryGetValue(current, out var resolved) ? resolved : Style.Default;
            for (int index = path.Count - 1; index >= 0; index--)
            {
                var key = path[index];
                parent = Merge(parent, table[key]);
                flat.Add(key, parent);
            }
            path.Clear();
            visiting.Clear();
        }
        return flat;
    }

    // Keep declarations sparse even after flattening. A named style can also be a conditional overlay.
    internal static Style Merge(Style baseStyle, Style overlay)
    {
        var reset = overlay.Reset;
        bool clearFill = reset.HasFlag(StyleReset.BackgroundColor);
        bool replaceFill = clearFill || overlay.BackgroundColor is not null ||
            overlay.BackgroundGradient != BackgroundGradientType.None;
        var result = baseStyle with
        {
            Reset = baseStyle.Reset | reset,
            Font = reset.HasFlag(StyleReset.Font) ? null : baseStyle.Font,
            Border = reset.HasFlag(StyleReset.Border) ? null : baseStyle.Border,
            ForeColor = overlay.ForeColor ?? (reset.HasFlag(StyleReset.ForeColor) ? null : baseStyle.ForeColor),
            BackgroundColor = overlay.BackgroundColor ?? (clearFill ? null : baseStyle.BackgroundColor),
            BackgroundImage = overlay.BackgroundImage ?? (reset.HasFlag(StyleReset.BackgroundImage) ? null : baseStyle.BackgroundImage),
            BackgroundGradientEndColor = replaceFill ? overlay.BackgroundGradientEndColor : baseStyle.BackgroundGradientEndColor,
            BackgroundGradient = replaceFill ? overlay.BackgroundGradient : baseStyle.BackgroundGradient,
            BackgroundGradientAngle = replaceFill ? overlay.BackgroundGradientAngle : baseStyle.BackgroundGradientAngle,
            Padding = overlay.Padding ?? (reset.HasFlag(StyleReset.Padding) ? null : baseStyle.Padding),
            LocalHorizontalAlignment = overlay.LocalHorizontalAlignment ?? baseStyle.LocalHorizontalAlignment,
            LocalVerticalAlignment = overlay.LocalVerticalAlignment ?? baseStyle.LocalVerticalAlignment,
            LocalWordWrap = overlay.LocalWordWrap ?? baseStyle.LocalWordWrap,
            Format = overlay.Format ?? (reset.HasFlag(StyleReset.Format) ? null : baseStyle.Format),
        };
        if (overlay.Font is not null) result = result.WithFont(overlay.Font, overlay.FontParts);
        if (overlay.Border is not null) result = result.WithBorder(overlay.Border, overlay.BorderEdges);
        return result;
    }

    /// <summary>The background fill for a resolved style as a <see cref="BrushStyle"/>, or null when there is no
    /// fill at all. Centralises the band/Tablix logic: <c>BackgroundColor</c> is the (gradient) start; when it is unset
    /// but an end colour exists (e.g. an RDL with a gradient type but no <c>BackgroundColor</c>) the end colour
    /// stands in as a solid so nothing is silently dropped.</summary>
    public static BrushStyle? BackgroundBrush(Style style)
    {
        var start = style.BackgroundColor ?? style.BackgroundGradientEndColor;
        if (start is null)
        {
            return null;
        }
        return new BrushStyle(start.Value, style.BackgroundGradientEndColor, style.BackgroundGradient, style.BackgroundGradientAngle);
    }
}
