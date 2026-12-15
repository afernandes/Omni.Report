using System.Globalization;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal sealed class MatrixMeasure
{
    private static readonly IComparer<string[]> PathOrder = Comparer<string[]>.Create((left, right) =>
    {
        for (int level = 0; level < Math.Min(left.Length, right.Length); level++)
        {
            int order = string.CompareOrdinal(left[level], right[level]);
            if (order != 0)
            {
                return order;
            }
        }
        return left.Length.CompareTo(right.Length);
    });

    private readonly TablixAggregation _aggregation;
    private readonly string _operand;

    public MatrixMeasure(TablixCell? cell, ExpressionEvaluator evaluator, IReadOnlyDictionary<string, Style>? namedStyles)
    {
        Template = cell?.Content as TextBoxElement;
        Title = cell?.MeasureTitle ?? Template?.Name ?? $"Measure {cell?.ColumnIndex ?? 1}";
        Style = Template is null ? Style.Default : StyleResolver.WithNamedBase(Template.Style, namedStyles);
        Background = StyleResolver.BackgroundBrush(Style);
        (_aggregation, _operand, _) = evaluator.ParseMeasureExpression(Template?.Expression ?? "0");
    }

    public string Title { get; }
    public TextBoxElement? Template { get; }
    public Style Style { get; }
    public BrushStyle? Background { get; }
    public string Format => Style.Format ?? (_aggregation == TablixAggregation.Count ? "N0" : "N2");

    // Reconcile intersections before computing subtotals so each page tile uses the same cell value.
    public void ReconcileCurrency(Dictionary<(string[] Row, string[] Col), decimal[]> intersections, int measureIndex, CultureInfo culture)
    {
        var format = Format;
        if (_aggregation != TablixAggregation.Sum || format.Length == 0 || format[0] is not ('C' or 'c'))
        {
            return;
        }
        int decimalPlaces = culture.NumberFormat.CurrencyDecimalDigits;
        if (format.Length > 1 && !int.TryParse(format.AsSpan(1), NumberStyles.None,
                CultureInfo.InvariantCulture, out decimalPlaces))
        {
            return;
        }
        if (decimalPlaces > 28)
        {
            return;
        }

        var remainders = new List<((string[] Row, string[] Col) Key, decimal Remainder)>();
        decimal total = 0m;
        decimal roundedTotal = 0m;
        foreach (var (key, values) in intersections)
        {
            decimal original = values[measureIndex];
            decimal rounded = decimal.Round(original, decimalPlaces, MidpointRounding.ToEven);
            total += original;
            roundedTotal += rounded;
            values[measureIndex] = rounded;
            if (original != rounded)
            {
                remainders.Add((key, original - rounded));
            }
        }
        decimal residual = decimal.Round(total, decimalPlaces, MidpointRounding.ToEven) - roundedTotal;
        if (residual == 0m)
        {
            return;
        }
        decimal adjustment = Math.Sign(residual);
        for (int i = 0; i < decimalPlaces; i++)
        {
            adjustment /= 10m;
        }
        var orderedRemainders = residual > 0m ? remainders.OrderByDescending(r => r.Remainder) : remainders.OrderBy(r => r.Remainder);
        foreach (var (key, _) in orderedRemainders.ThenBy(r => r.Key.Row, PathOrder)
                     .ThenBy(r => r.Key.Col, PathOrder))
        {
            intersections[key][measureIndex] += adjustment;
            residual -= adjustment;
            if (residual == 0m)
            {
                break;
            }
        }
    }

    public decimal EvaluateContribution(ExpressionEvaluator evaluator, IReportExpressionContext context, bool strict = false)
    {
        if (string.IsNullOrWhiteSpace(_operand))
        {
            return 0m;
        }
        try
        {
            var value = evaluator.Evaluate(_operand, context);
            if (value is null or DBNull)
            {
                return 0m;
            }
            return _aggregation == TablixAggregation.Count ? 1m : Convert.ToDecimal(value, context.Culture);
        }
        catch (Exception ex) when (!strict && ex is (ExpressionParseException or ExpressionEvaluationException
            or FormatException or InvalidCastException or OverflowException))
        {
            return 0m;
        }
    }
}
