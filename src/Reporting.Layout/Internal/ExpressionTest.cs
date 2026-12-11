using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Styling;
using Row = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<string, object?>>;

namespace Reporting.Layout.Internal;

/// <summary>Observes emitted occurrences on the final pass. Measurement passes never publish results.</summary>
internal sealed class ExpressionTest(string? elementId, string expression, int recordIndex, bool template, int? measureIndex, bool useElementFormat)
{
    private const int RecordLimit = 100;
    private readonly List<string> _records = [];
    private string? _value;
    private bool _empty;
    private bool _limited;

    internal string Expression => expression;
    internal bool Matches(ReportElement element) => element.Id == elementId;
    internal bool TestsMeasure => measureIndex.HasValue;
    internal bool TestsDetailHeight => elementId is null;

    internal void ObserveDetailHeight(Geometry.Unit height, IReportExpressionContext context)
    {
        if (SelectRecord(context, null, null))
        {
            _value = string.Format(context.Culture, "{0:0.##} mm", height.ToMm());
        }
    }

    private bool SelectRecord(IReportExpressionContext context, string? masterField, string? masterSource)
    {
        if (_records.Count == RecordLimit)
        {
            _limited = true;
            return false;
        }
        string label = (_records.Count + 1).ToString(context.Culture);
        if (masterSource is not null && masterField is not null)
            label += $" · {masterSource}.{masterField} = {context.GetSource(masterSource)?[masterField]}";
        else if (context.Fields.Keys.FirstOrDefault() is { } field)
            label += $" · {field} = {context.Fields[field]}";
        _records.Add(label);
        return _records.Count - 1 == recordIndex;
    }

    internal void Observe(ReportElement element, IReportExpressionContext context, ExpressionEvaluator evaluator,
        IReadOnlyList<Row>? rows, string? masterField, string? masterSource,
        IReadOnlyDictionary<string, Style>? styles, CancellationToken cancellationToken, string? elementFormat = null)
    {
        if (!SelectRecord(context, masterField, masterSource)) return;
        if (measureIndex is { } index && element is TablixElement matrix)
        {
            if (!string.IsNullOrWhiteSpace(matrix.MasterRelation) && masterSource is null)
                throw new InvalidOperationException($"Master relation '{matrix.MasterRelation}' is unavailable.");
            if (rows is null || rows.Count == 0) { _empty = true; return; }
            if (!evaluator.ParseMeasureExpression(expression).IsSupported)
                throw new ArgumentException("A matrix measure must use a row expression, Sum or Count.", nameof(expression));
            var cells = matrix.GetMeasureCells();
            var cell = cells[index];
            var text = (TextBoxElement)cell.Content!;
            var edited = matrix with { Cells = new(matrix.Cells.Select(c => c == cell
                ? c with { Content = text with { Expression = expression } } : c)) };
            var plan = new TablixRenderer.MatrixPlan(edited, rows, evaluator, new TemplateRenderer(evaluator),
                context, styles, cancellationToken, index);
            _value = TablixRenderer.FormatNumber(plan.Total(index), plan.Measures[index].Format, context.Culture);
            return;
        }
        if (useElementFormat && element is LabelElement)
        {
            _value = expression;
            return;
        }
        string formula = expression;
        string? format = useElementFormat ? elementFormat : null;
        if (template)
        {
            if (!TemplateRenderer.TryGetSingleValue(expression, out formula, out var inlineFormat))
            {
                _value = new TemplateRenderer(evaluator).Render(expression, context);
                return;
            }
            format = inlineFormat ?? format;
        }
        object? value = evaluator.Evaluate(formula, context);
        _value = value is null or DBNull ? null : ValueFormatter.Format(value, format, context.Culture);
    }

    internal ExpressionTestResult Result()
    {
        if (recordIndex > 0 && recordIndex >= _records.Count)
            throw new ArgumentOutOfRangeException(nameof(recordIndex), "The selected record is no longer available.");
        return new(_records.AsReadOnly(), _value, _empty, _limited);
    }
}
