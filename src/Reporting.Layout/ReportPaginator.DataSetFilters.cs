using System.Globalization;
using Reporting.Expressions;
using Reporting.Layout.Internal;
using Row = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<string, object?>>;

namespace Reporting.Layout;

public sealed partial class ReportPaginator
{
    // Prepare one shared view per source, before joins and both pagination passes.
    // Never change the input dictionary: a nested report can share it with its parent.
    private Dictionary<string, List<Row>> PrepareDataSets(PaginationRequest request,
        Dictionary<string, List<Row>> sources)
    {
        var def = request.Definition;
        var culture = def.Metadata.TryGetValue("Language", out var lang) ? TryGetCulture(lang) : null;
        Dictionary<string, List<Row>>? prepared = null;
        foreach (var source in def.DataSources)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if ((string.IsNullOrWhiteSpace(source.FilterExpression) && source.SortExpressions.Count == 0)
                || !sources.TryGetValue(source.Name, out var rows))
            {
                continue;
            }

            var ctx = new ReportExpressionContext(_evaluator, culture)
            {
                CancellationToken = _cancellationToken,
                ReportName = def.Name ?? string.Empty
            };
            ApplyParameters(ctx, request);
            ctx.PrimeReportScope(rows);
            InitializeVariables(ctx, def);
            foreach (var (name, data) in sources) ctx.RegisterDataset(name, data);

            void BindRow(Row row)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                ctx.SetCurrentRowNoSnapshot(row);
                ctx.SetSourceCurrentRow(source.Name, row);
                BindCalculatedFields(ctx, source);
            }

            if (!string.IsNullOrWhiteSpace(source.FilterExpression))
            {
                foreach (var (value, limit) in _evaluator.DataSetFilters(source.FilterExpression, ctx))
                {
                    if (limit is null)
                    {
                        rows = rows.Where(row =>
                        {
                            BindRow(row);
                            return IsTruthy(value());
                        }).ToList();
                    }
                    else
                    {
                        ctx.SetCurrentRowNoSnapshot(Array.Empty<KeyValuePair<string, object?>>());
                        rows = SelectTopRows(rows, limit(), source.Name, ctx.Culture, row =>
                        {
                            BindRow(row);
                            return value();
                        });
                    }
                }
            }
            if (source.SortExpressions.Count > 0)
            {
                var iterations = rows.Select(row => new IterationRow(row)).ToList();
                rows = ApplyFilterAndSort(iterations, null, source.SortExpressions, ctx, source.Name)
                    .Select(row => row.Fields).ToList();
            }
            prepared ??= new(sources, sources.Comparer);
            prepared[source.Name] = rows;
        }
        return prepared ?? sources;
    }

    private void BindCalculatedFields(ReportExpressionContext context, Reporting.Data.DataSourceDefinition source)
    {
        // Preserve the detail band's behavior for invalid calculated fields.
        foreach (var field in source.CalculatedFields)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            object? value;
            try { value = _evaluator.Evaluate(field.Expression, context); }
            catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException) { value = null; }
            context.SetCalculatedField(field.Name, value);
        }
    }

    private List<Row> SelectTopRows(List<Row> rows, object? count, string name, CultureInfo culture,
        Func<Row, object?> evaluate)
    {
        if (!decimal.TryParse(Convert.ToString(count, CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var n) || n < 0 || n > int.MaxValue || n != decimal.Truncate(n))
        {
            throw new InvalidOperationException($"DataSet '{name}': TopN requires a non-negative integer.");
        }

        if (n == 0) return [];
        if (n >= rows.Count) return rows;

        var comparer = Comparer<object?>.Create((a, b) => ExpressionEvaluator.CompareFilterValues(a, b, culture));
        var highest = new PriorityQueue<object?, object?>(comparer);
        var keys = new object?[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            var key = keys[i] = evaluate(rows[i]);
            if (highest.Count < (int)n) highest.Enqueue(key, key);
            else highest.EnqueueDequeue(key, key);
        }

        // Include ties at the cutoff and preserve source order until an explicit sort.
        var cutoff = highest.Peek();
        var selected = new List<Row>();
        for (var i = 0; i < rows.Count; i++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (comparer.Compare(keys[i], cutoff) >= 0) selected.Add(rows[i]);
        }
        return selected;
    }
}
