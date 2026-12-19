using Reporting.Common;
using Reporting.Data;
using Reporting.Expressions;
using Reporting.Layout.Internal;
using Reporting.Layout.Tabular;
using Reporting.Styling;
using Row = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<string, object?>>;

namespace Reporting.Layout.Pagination;

/// <summary>Consumes the same reconciled intersections as layout, before any row or column tiling.</summary>
internal sealed class MatrixAnalysisCollector(
    AnalysisProjection projection, MatrixAnalysis region, ReportDefinition definition,
    IReadOnlyDictionary<string, List<Row>> sources, TemplateRenderer templates, CancellationToken cancellationToken)
    : IAnalysisCollector
{
    private readonly MasterMatrixScope? _master = region.Master is null ? null : new(definition, sources, cancellationToken);
    private readonly IReadOnlyDictionary<string, Style>? _styles = definition.NamedStyles.Count == 0
        ? null : StyleResolver.FlattenNamedStyles(definition.NamedStyles);
    private readonly List<List<object?>> _rows = [];
    private readonly List<string> _headers = [];
    private readonly List<string?> _formats = [];
    private readonly Dictionary<EquatableArray<string>, int> _offsets = [];
    private string _culture = "";

    public void Start(ReportExpressionContext context)
    {
        _culture = context.Culture.Name;
        foreach (var column in projection.Columns.Take(projection.Rectangular ? region.RowWidth : projection.Columns.Count))
        {
            _headers.Add(column.Title.Trim());
            _formats.Add(column.Format);
        }
    }

    public void Add(ReportExpressionContext context, ExpressionEvaluator evaluator, CancellationToken token)
    {
        var matrix = region.Matrix;
        if (matrix.PropertyExpressions.TryGetValue("Visible", out var visible)
            ? !evaluator.Evaluate<bool>(visible, context) : !matrix.Visible)
        {
            return;
        }
        var rows = _master is null ? sources[region.Source] : _master.GetRows(matrix, context, out _);
        if (rows.Count == 0) return;
        var plan = new TablixRenderer.MatrixPlan(matrix with { DataSetName = region.Source }, rows, evaluator,
            templates, context, _styles, token, strictAnalysis: true);
        int measureStart = projection.Columns.Count - plan.Measures.Length;
        var offsets = new int[plan.ColumnLeaves.Count];
        if (projection.Rectangular)
        {
            for (int c = 0; c < offsets.Length; c++)
            {
                token.ThrowIfCancellationRequested();
                var path = plan.ColumnLeaves[c];
                var key = new EquatableArray<string>(path);
                if (!_offsets.TryGetValue(key, out int offset))
                {
                    offset = _headers.Count;
                    _offsets.Add(key, offset);
                    for (int i = 0; i < plan.Measures.Length; i++)
                    {
                        var column = projection.Columns[measureStart + i];
                        _headers.Add($"{string.Join(" / ", path)} · {column.Title}".Trim());
                        _formats.Add(column.Format ?? plan.Measures[i].Format);
                    }
                }
                offsets[c] = offset;
            }
        }
        else
        {
            for (int i = 0; i < plan.Measures.Length; i++)
            {
                _formats[measureStart + i] ??= plan.Measures[i].Format;
            }
        }
        foreach (var row in plan.RowLeaves)
        {
            token.ThrowIfCancellationRequested();
            var prefix = new List<object?>();
            if (region.Master is { } master) prefix.Add(context.GetSource(master.ParentSource)?[master.ParentField]);
            prefix.AddRange(row);
            if (projection.Rectangular)
            {
                Pad(prefix);
                _rows.Add(prefix);
            }
            for (int c = 0; c < plan.ColumnLeaves.Count; c++)
            {
                token.ThrowIfCancellationRequested();
                var path = plan.ColumnLeaves[c];
                if (!plan.TryGetIntersection(row, path, out var values)) continue;
                if (projection.Rectangular)
                {
                    for (int i = 0; i < values.Length; i++) prefix[offsets[c] + i] = values[i];
                }
                else
                {
                    _rows.Add([.. prefix, .. path, .. values.Cast<object?>()]);
                }
            }
        }
    }

    private void Pad(List<object?> row)
    {
        while (row.Count < _headers.Count) row.Add(null);
    }

    public AnalysisTable Finish()
    {
        // Later masters may introduce additional periods. Earlier rows keep blank cells for those periods.
        if (projection.Rectangular)
        {
            foreach (var row in _rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Pad(row);
            }
        }
        return new(projection.Name, _culture, _headers, _formats, _rows) { GroupColumn = projection.GroupColumn };
    }
}
