using Reporting.Elements;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Rendering;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    /// <summary>Pre-materializes the required data sources' rows (so sub-detail bands can
    /// iterate them in-memory).
    /// <para>Every source is read EXACTLY ONCE here; <see cref="BuildIterationRows"/> then works off that
    /// snapshot. It used to re-read the primary (and, in master-detail, the child) on its own, which meant a
    /// SQL-backed report issued the same query twice — four times for master-detail — and held two copies of
    /// the same rows in memory.</para></summary>
    private async Task<Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>>
        MaterializeAsync(PaginationRequest request, CancellationToken ct, IEnumerable<string>? selectedSources = null)
    {
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("data", ct);
        var allSources = new Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var name in selectedSources ?? RequiredSources(request))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!request.DataSources.TryGet(name, out var ds)) continue;
            var rows = new List<IReadOnlyList<KeyValuePair<string, object?>>>();
            try
            {
                await foreach (var record in ds.ReadAsync(ct).ConfigureAwait(false))
                {
                    ct.ThrowIfCancellationRequested();
                    Reporting.Diagnostics.ReportTelemetry.RecordRows(1);
                    _budget.SourceRow();
                    rows.Add(record.ToKeyValuePairs().ToList());
                }
            }
            catch (Exception ex) when (_expressionTest is not null && ex is not (OperationCanceledException or PaginationLimitExceededException))
            {
                throw new ExpressionSourceReadException(name, ex);
            }
            allSources[name] = rows;
        }
        operation.Complete();
        return allSources;
    }

    /// <summary>Builds the Detail band's iteration list from the already-read <paramref name="allSources"/>
    /// snapshot — no I/O of its own, so each source is read exactly once per pagination.</summary>
    private List<IterationRow> BuildIterationRows(
        PaginationRequest request,
        Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources)
    {
        var primaryName = request.Definition.Detail.DataSetName;
        if (string.IsNullOrWhiteSpace(primaryName))
        {
            _budget.IterationRow();
            return [new IterationRow([])];
        }
        var iteration = new List<IterationRow>();
        if (!allSources.TryGetValue(primaryName, out var primaryRows)) return iteration;

        // Pick up master-detail relations declared on the primary source. When at least one
        // is present, the iteration becomes nested (per parent row → per child row of the
        // first relation), and Detail bands receive both source contexts so qualified
        // references like {Fields.Clientes.nome} work inside a Pedido row.
        var primaryDef = request.Definition.DataSources
            .FirstOrDefault(d => string.Equals(d.Name, primaryName, StringComparison.Ordinal));
        var relations = primaryDef?.Relations ?? Reporting.Common.EquatableArray<Reporting.Data.DataRelation>.Empty;

        // When the Detail band has sub-details declared, the parent Detail must fire ONCE
        // per parent row (NOT per child). The sub-detail loops handle child iteration
        // themselves at render time. This matches DevExpress XtraReports' DetailReportBand
        // and FastReport's sub-band semantics — flattening the iteration would render the
        // parent multiple times, which is rarely desired.
        bool hasSubDetails = request.Definition.Detail.SubDetails.Count > 0;

        // A matrix owns its child iteration. Keep one enclosing occurrence for every master,
        // including masters with no children and details containing only consolidated matrices.
        if (relations.Count == 0 || hasSubDetails || MasterMatrixScope.DetailMatrices(request.Definition.Detail.Elements).Any())
        {
            // No relations — single-source iteration. Wrap each row in an IterationRow with
            // the primary source's snapshot so qualified Fields.<primary>.X still resolves.
            foreach (var row in primaryRows)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var sources = new Dictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>(
                    StringComparer.OrdinalIgnoreCase)
                { [primaryName] = row };
                _budget.IterationRow();
                iteration.Add(new IterationRow(row, sources));
            }
            return iteration;
        }

        // Master-detail iteration. For simplicity (and matching Crystal/SSRS's "one detail
        // band per child row" model), we pick the FIRST relation as the iteration driver.
        // Reports with multiple parallel child relations should use sub-bands or split into
        // separate reports — true cartesian explosion is rarely useful.
        var rel = relations[0];
        if (!allSources.TryGetValue(rel.ChildSource, out var childRows))
        {
            // Child source not registered — fall back to parent-only iteration.
            foreach (var row in primaryRows)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var sources = new Dictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>(
                    StringComparer.OrdinalIgnoreCase)
                { [primaryName] = row };
                _budget.IterationRow();
                iteration.Add(new IterationRow(row, sources));
            }
            return iteration;
        }

        // Child rows come from the same snapshot — for each parent, emit one IterationRow per matching child.
        foreach (var parentRow in primaryRows)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var parentKey = ValueOf(parentRow, rel.ParentField);
            bool anyMatch = false;
            foreach (var childRow in childRows)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var childKey = ValueOf(childRow, rel.ChildField);
                if (!KeysMatch(parentKey, childKey)) continue;
                anyMatch = true;
                var sources = new Dictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>(
                    StringComparer.OrdinalIgnoreCase)
                {
                    [primaryName] = parentRow,
                    [rel.ChildSource] = childRow,
                };
                // Live "Fields" stays bound to the child row — that's the Detail band's
                // natural iteration; parent fields are still reachable via Fields.<Parent>.X.
                _budget.IterationRow();
                iteration.Add(new IterationRow(childRow, sources));
            }
            // Optional left-join behavior: parents with no children still emit a row so group
            // headers/footers fire. Detail-only reports are typically inner-joined; uncomment
            // below to opt into outer behavior.
            // if (!anyMatch) {
            //     var sources = new Dictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>(
            //         StringComparer.OrdinalIgnoreCase) { [primaryName] = parentRow };
            //     iteration.Add(new IterationRow(parentRow, sources));
            // }
            _ = anyMatch;
        }
        return iteration;
    }

    // Data regions may use a default dataset even when their containing detail is unbound.
    private static string? ResolveDefaultRegionSource(ReportDefinition definition, string? primaryDataSource,
        IEnumerable<string> registeredNames)
    {
        if (!string.IsNullOrWhiteSpace(definition.Detail.DataSetName)) return definition.Detail.DataSetName;
        return primaryDataSource ?? definition.DataSources.FirstOrDefault()?.Name ?? registeredNames.FirstOrDefault();
    }

    private static object? ValueOf(IReadOnlyList<KeyValuePair<string, object?>> row, string fieldName)
    {
        foreach (var kv in row)
        {
            if (string.Equals(kv.Key, fieldName, StringComparison.Ordinal)) return kv.Value;
        }
        return null;
    }

    private static bool KeysMatch(object? a, object? b)
    {
        if (a is null) return b is null;
        if (b is null) return false;
        if (a.Equals(b)) return true;
        // Coerce numeric types so int parent.id matches long/decimal child.cliente_id.
        if (IsNumeric(a) && IsNumeric(b))
        {
            try { return Convert.ToDecimal(a) == Convert.ToDecimal(b); }
            catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException) { /* not decimal-comparable → fall through to string compare */ }
        }
        return string.Equals(a.ToString(), b.ToString(), StringComparison.Ordinal);
    }

    private static bool IsNumeric(object o) =>
        o is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    /// <summary>Applies an RDL-style filter (drop rows whose expression evaluates falsy)
    /// followed by a multi-key stable sort. Returns a possibly-new list; if no filter and no
    /// sort apply, the input is returned as-is (zero-cost no-op).</summary>
    /// <remarks>
    /// The filter expression is treated as truthy iff (a) bool true, (b) non-empty string,
    /// (c) non-zero numeric, (d) non-null reference. The same convention applies everywhere
    /// expressions are coerced to bool. Sort comparators handle IComparable correctly and
    /// fall back to ordinal string compare when types differ — matches the SSRS behaviour.
    /// </remarks>
    private List<IterationRow> ApplyFilterAndSort(
        IReadOnlyList<IterationRow> rows,
        string? filterExpression,
        Reporting.Common.EquatableArray<Reporting.Data.SortDescriptor> sorts,
        ReportExpressionContext ctx,
        string? primarySourceName)
    {
        if (string.IsNullOrEmpty(filterExpression) && sorts.Count == 0)
        {
            return rows is List<IterationRow> alreadyList ? alreadyList : rows.ToList();
        }
        // Filter pass — evaluate expression per row.
        var filtered = new List<IterationRow>(rows.Count);
        foreach (var row in rows)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            ctx.SetCurrentRowNoSnapshot(row.Fields);
            if (row.SourceRows is { } srs)
            {
                foreach (var kv in srs) ctx.SetSourceCurrentRow(kv.Key, kv.Value);
            }
            else if (primarySourceName is not null)
            {
                ctx.SetSourceCurrentRow(primarySourceName, row.Fields);
            }
            if (!string.IsNullOrEmpty(filterExpression))
            {
                var result = _evaluator.Evaluate(filterExpression, ctx);
                if (!IsTruthy(result)) continue;
            }
            filtered.Add(row);
        }
        // Sort pass — composite stable sort by evaluating each sort expression per row.
        if (sorts.Count == 0) return filtered;
        // Pre-evaluate sort keys for each row once to avoid re-evaluation during compare.
        var keyed = new (IterationRow Row, object?[] Keys, int Index)[filtered.Count];
        for (int i = 0; i < filtered.Count; i++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var row = filtered[i];
            ctx.SetCurrentRowNoSnapshot(row.Fields);
            if (row.SourceRows is { } srs)
            {
                foreach (var kv in srs) ctx.SetSourceCurrentRow(kv.Key, kv.Value);
            }
            else if (primarySourceName is not null)
            {
                ctx.SetSourceCurrentRow(primarySourceName, row.Fields);
            }
            var keys = new object?[sorts.Count];
            for (int s = 0; s < sorts.Count; s++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                keys[s] = _evaluator.Evaluate(sorts[s].Expression, ctx);
            }
            keyed[i] = (row, keys, i);
        }
        try
        {
            Array.Sort(keyed, (a, b) =>
            {
                for (int s = 0; s < sorts.Count; s++)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    var cmp = CompareValues(a.Keys[s], b.Keys[s]);
                    if (cmp != 0)
                    {
                        return sorts[s].Direction == Reporting.Data.SortDirection.Descending ? -cmp : cmp;
                    }
                }
                return a.Index.CompareTo(b.Index);
            });
        }
        catch (InvalidOperationException error) when (error.InnerException is OperationCanceledException && _cancellationToken.IsCancellationRequested)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        _cancellationToken.ThrowIfCancellationRequested();
        return keyed.Select(k => k.Row).ToList();
    }

    private static bool IsTruthy(object? v) => v switch
    {
        null => false,
        bool b => b,
        string s => !string.IsNullOrEmpty(s),
        byte n => n != 0,
        short n => n != 0,
        int n => n != 0,
        long n => n != 0L,
        float n => n != 0f,
        double n => n != 0d,
        decimal n => n != 0m,
        _ => true,
    };

    private static int CompareValues(object? a, object? b)
    {
        if (a is null && b is null) return 0;
        if (a is null) return -1;
        if (b is null) return 1;
        if (a is IComparable ca && a.GetType() == b.GetType()) return ca.CompareTo(b);
        // Numeric coercion — int vs decimal etc. compare by decimal.
        if (IsNumeric(a) && IsNumeric(b))
        {
            try { return Convert.ToDecimal(a).CompareTo(Convert.ToDecimal(b)); }
            catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException) { /* not decimal-comparable → fall through to string compare */ }
        }
        return string.CompareOrdinal(a.ToString(), b.ToString());
    }
}
