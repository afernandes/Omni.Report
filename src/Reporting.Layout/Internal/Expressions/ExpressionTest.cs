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
    internal IReadOnlyList<ConditionalFormat>? Rules { get; init; }
    private Style? _baseStyle;
    private Style? _style;
    private readonly Dictionary<string, int> _winners = new(StringComparer.Ordinal);
    private readonly List<int> _matches = [];
    private string? _value;
    private bool _empty;
    private bool _limited;

    internal bool TestsBarcode { get; init; }
    private BarcodeElement? _barcode;
    private Reporting.Barcode.Gs1.Gs1Data? _gs1;

    internal void ObserveBarcode(BarcodeElement element, string value, IReportExpressionContext context, Reporting.Barcode.Gs1.Gs1Data? gs1 = null)
    {
        if (TestsBarcode && Matches(element) && SelectRecord(context, null, null))
        {
            _barcode = element;
            _gs1 = gs1;
            _value = value;
        }
    }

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

    internal void ObserveCell(ReportElement? cell, Style declaration, ExpressionEvaluator evaluator,
        IReportExpressionContext context, IReadOnlyDictionary<string, Style>? styles, string? label = null)
    {
        if (Rules is null || cell is null || !Matches(cell)) return;
        int previous = _records.Count;
        bool selected = SelectRecord(context, null, null);
        if (label is not null && previous < _records.Count) _records[previous] = $"{previous + 1} · {label}";
        if (!selected) return;
        _baseStyle = StyleResolver.WithNamedBase(declaration, styles);
        _style = StyleResolver.ResolveRules(declaration, Rules, evaluator, context, styles, _matches, _winners);
    }

    internal void Observe(ReportElement element, IReportExpressionContext context, ExpressionEvaluator evaluator,
        IReadOnlyList<Row>? rows, string? masterField, string? masterSource,
        IReadOnlyDictionary<string, Style>? styles, CancellationToken cancellationToken, string? elementFormat = null)
    {
        if (!SelectRecord(context, masterField, masterSource)) return;
        if (Rules is not null)
        {
            var declaration = StyleResolver.Declaration(element);
            _baseStyle = StyleResolver.WithNamedBase(declaration, styles);
            _style = StyleResolver.ResolveRules(declaration, Rules, evaluator, context, styles, _matches, _winners);
            return;
        }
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
            var edited = matrix with
            {
                Cells = new(matrix.Cells.Select(c => c == cell
                ? c with { Content = text with { Expression = expression } } : c))
            };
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
        return new(_records.AsReadOnly(), _value, _empty, _limited) { Barcode = _barcode, Gs1 = _gs1, WinningRules = _winners, BaseStyle = _baseStyle, EffectiveStyle = _style, MatchedRules = _matches.AsReadOnly() };
    }
}
