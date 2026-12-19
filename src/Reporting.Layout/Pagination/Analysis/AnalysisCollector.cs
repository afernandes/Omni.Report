using System.Globalization;
using Reporting.Data;
using Reporting.Expressions;
using Reporting.Layout.Tabular;

namespace Reporting.Layout.Pagination;

internal sealed class AnalysisCollector(AnalysisProjection projection, IAnalysisSink? sink = null) : IAnalysisCollector
{
    private readonly List<IReadOnlyList<object?>> _rows = [];
    private string _culture = string.Empty;

    public void Start(ReportExpressionContext context)
    {
        _culture = context.Culture.Name;
        sink?.Start(Finish());
    }

    public void Add(ReportExpressionContext context, ExpressionEvaluator evaluator, CancellationToken token)
    {
        var values = new object?[projection.Columns.Count];
        for (int index = 0; index < values.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var column = projection.Columns[index];
            var value = evaluator.Evaluate(column.Expression, context);
            values[index] = ConvertScalar(value, column, context.Culture);
        }
        if (sink is null) _rows.Add(values);
        else sink.WriteRow(values);
    }

    private static object? ConvertScalar(object? value, AnalysisColumn column, CultureInfo culture)
    {
        if (value is null or DBNull) return null;
        if (value is DateOnly day) value = day.ToDateTime(TimeOnly.MinValue);
        if (value is Guid or char) value = value.ToString();
        var actual = value switch
        {
            byte or sbyte or short or ushort or int or uint or long or ulong => AnalysisValueType.Integer,
            decimal => AnalysisValueType.Number,
            double real when double.IsFinite(real) => AnalysisValueType.Number,
            float single when float.IsFinite(single) => AnalysisValueType.Number,
            DateTime => AnalysisValueType.DateTime,
            bool => AnalysisValueType.Boolean,
            string => AnalysisValueType.Text,
            _ => throw new InvalidOperationException($"Unsupported scalar in analysis column '{column.Title}'.")
        };
        if (column.Type == AnalysisValueType.Text) return Convert.ToString(value, culture);
        if (column.Type == AnalysisValueType.Auto || actual == column.Type ||
            column.Type == AnalysisValueType.Number && actual == AnalysisValueType.Integer)
        {
            return value;
        }
        throw new InvalidOperationException($"Analysis column '{column.Title}' expects {column.Type}, received {actual}.");
    }

    public AnalysisTable Finish() => new(projection.Name, _culture,
        projection.Columns.Select(c => c.Title.Trim()).ToArray(), projection.Columns.Select(c => c.Format).ToArray(), _rows)
    { GroupColumn = projection.GroupColumn };
}
