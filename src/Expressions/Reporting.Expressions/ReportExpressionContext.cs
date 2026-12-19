using Reporting.Common;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Globalization;
using Reporting.Aggregates;

namespace Reporting.Expressions;

/// <summary>
/// Default mutable implementation of <see cref="IReportExpressionContext"/>. Holds the
/// current row, plus all rows of the current group and report scope so that <see cref="EvaluateAggregate"/>
/// can compute sums/averages/etc. without re-walking the data source.
/// </summary>
public sealed partial class ReportExpressionContext : IReportExpressionContext, INamedGroupExpressionContext
{
    private readonly ExpressionEvaluator _evaluator;
    private readonly BoundedCache<string, bool> _aggregateEligibility = new(256, StringComparer.Ordinal);
    private readonly ConditionalWeakTable<List<DictionaryLookup>, Dictionary<string, FieldAggregateAccumulator>> _fieldAggregates = new();
    /// <summary>Cancellation for row processing, aggregates and lookups within this execution.</summary>
    public CancellationToken CancellationToken { get; set; }

    private readonly List<DictionaryLookup> _reportRows = [];
    private readonly List<DictionaryLookup> _groupRows = [];
    private readonly List<GroupExpressionScope> _groups = [];
    private GroupExpressionScope? _selectedGroup;
    private GroupExpressionScope? _itemScope;

    /// <summary>Expose related rows to named aggregates in a sub-detail footer without replacing the active report group.</summary>
    public IDisposable UseItemScope(string name, IEnumerable<IEnumerable<KeyValuePair<string, object?>>> rows)
    {
        var previous = _itemScope;
        var scope = new GroupExpressionScope(name, null);
        using (SelectGroup(scope)) PrimeGroupScope(rows);
        _itemScope = scope;
        return new GroupScopeSelection(() => _itemScope = previous);
    }
    internal void AccumulateGroupFields(HashSet<(string Field, bool CountOnly)> fields)
    {
        foreach (var group in _groups) group.Accumulate(fields, _fieldsLookup);
    }

    private List<DictionaryLookup> CurrentGroupRows => (_selectedGroup ?? _groups.LastOrDefault())?.Rows ?? _groupRows;
    private readonly List<DictionaryLookup> _pageRows = [];
    /// <summary>When set, supersedes <see cref="_reportRows"/> for <see cref="AggregateScope.Report"/>
    /// so report-scoped aggregates yield the dataset grand total in <em>any</em> band — including
    /// those (ReportHeader, PageHeader) that render before the detail loop has accumulated rows.
    /// Null until <see cref="PrimeReportScope"/> runs, so the incremental-accumulation contract
    /// used by direct-context unit tests stays intact.</summary>
    private List<DictionaryLookup>? _reportScopeOverride;
    private readonly DictionaryLookup _fieldsLookup = new();
    /// <summary>Per-data-source current-row lookup. Populated by the paginator so qualified
    /// field references <c>Fields.SourceName.X</c> can resolve to <em>any</em> source's
    /// current record, not just the iterated one.</summary>
    private readonly Dictionary<string, DictionaryLookup> _sources = new(StringComparer.OrdinalIgnoreCase);
    // All rows of each named dataset, for cross-dataset Lookup/LookupSet (SSRS-style). Distinct from
    // _sources, which holds only the current row of each source for qualified field references.
    private readonly Dictionary<string, List<DictionaryLookup>> _datasets = new(StringComparer.OrdinalIgnoreCase);
    // ReportItems!Name.Value: the last value each named text box rendered to, filled as the renderer
    // walks the bands so a later band can read an earlier one's value (e.g. a footer echoing the body).
    private readonly Dictionary<string, object?> _reportItems = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a context.</summary>
    /// <param name="evaluator">Evaluator used for aggregates and lookups. Sharing the report's own keeps the
    /// parse cache warm; null builds a private one.</param>
    /// <param name="culture">Culture driving formatting. Defaults to <c>pt-BR</c> — a report that must render
    /// identically on every machine should pass its own rather than rely on this.</param>
    public ReportExpressionContext(ExpressionEvaluator? evaluator = null, CultureInfo? culture = null)
    {
        _evaluator = evaluator ?? new ExpressionEvaluator();
        Culture = culture ?? CultureInfo.GetCultureInfo("pt-BR");
        ParametersStore = new DictionaryLookup();
        VariablesStore = new DictionaryLookup();
        Variables = new LayeredVariableLookup(VariableStores);
        Now = DateTimeOffset.UtcNow.UtcDateTime;
        UserName = Environment.UserName ?? "anonymous";
    }

    /// <summary>Writable parameter store. The host fills it before the run; expressions read it as
    /// <see cref="Parameters"/>.</summary>
    public DictionaryLookup ParametersStore { get; }

    /// <summary>Writable variable store, filled as report-level variables are evaluated.</summary>
    public DictionaryLookup VariablesStore { get; }

    /// <summary>Fields of the row being rendered. Changes on every <see cref="SetCurrentRow"/>.</summary>
    public IValueLookup Fields => _fieldsLookup;

    /// <summary>Read-only view of <see cref="ParametersStore"/>.</summary>
    public IValueLookup Parameters => ParametersStore;

    /// <summary>Read-only view of <see cref="VariablesStore"/>.</summary>
    public IValueLookup Variables { get; }

    /// <summary>Stores a variable in the selected group instance, isolated from ancestors and later groups.</summary>
    public void SetGroupVariable(string name, object? value)
        => (_selectedGroup ?? _groups.LastOrDefault() ?? throw new InvalidOperationException("No active group.")).Variables.Set(name, value);

    private IEnumerable<DictionaryLookup> VariableStores()
    {
        int last = _selectedGroup is null ? _groups.Count - 1 : _groups.IndexOf(_selectedGroup);
        for (int index = last; index >= 0; index--) yield return _groups[index].Variables;
        yield return VariablesStore;
    }

    /// <summary>Key of the group instance being rendered, or null outside a group.</summary>
    public object? GroupKey { get; set; }

    /// <summary>Page currently being emitted, 1-based.</summary>
    public int PageNumber { get; set; } = 1;

    /// <summary>Total page count. Only correct on the paginator's second pass — on the first it is a
    /// placeholder, which is why <c>Page.Total</c> needs that pass at all.</summary>
    public int TotalPages { get; set; } = 1;

    /// <summary>Timestamp for the run. Captured once at construction so every <c>Now()</c> in the report
    /// agrees, instead of drifting between the first page and the last.</summary>
    public DateTime Now { get; set; }

    /// <summary>Date part of <see cref="Now"/>.</summary>
    public DateTime Today => Now.Date;

    /// <summary>User the report runs as. Defaults to the OS user; a server host should set its own.</summary>
    public string UserName { get; set; }

    /// <summary>Report name, exposed to expressions as <c>Globals!ReportName</c>.</summary>
    public string ReportName { get; set; } = string.Empty;

    /// <summary>Culture used for formatting. Fixed at construction — changing it mid-run would make one
    /// report render in two conventions.</summary>
    public CultureInfo Culture { get; }

    /// <summary>Sets the field values for the current row and pushes a snapshot into the scope buffers.</summary>
    public void SetCurrentRow(IEnumerable<KeyValuePair<string, object?>> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        // Reset and refill the live lookup
        foreach (var key in _fieldsLookup.Keys.ToArray())
        {
            _fieldsLookup.Remove(key);
        }
        var snapshot = new DictionaryLookup();
        foreach (var kv in fields)
        {
            _fieldsLookup.Set(kv.Key, kv.Value);
            snapshot.Set(kv.Key, kv.Value);
        }
        _reportRows.Add(snapshot);
        if (_groups.Count == 0)
        {
            _groupRows.Add(snapshot);
        }
        else
        {
            foreach (var group in _groups) group.Rows.Add(snapshot);
        }
        _pageRows.Add(snapshot);
    }

    /// <summary>Pushes a single calculated-field value into the live <see cref="Fields"/>
    /// lookup, additive — does NOT clear any existing field. Used by the paginator to
    /// inject RDL-style calculated fields (<c>&lt;CalculatedField&gt;</c>) after the raw
    /// row has been published, so subsequent expressions see <c>Fields.{CalcName}</c>.
    /// </summary>
    /// <remarks>
    /// Calculated fields can reference earlier calculated fields by name, provided the
    /// paginator evaluates them in declaration order. We don't enforce a cycle check
    /// here — the evaluator throws naturally on infinite recursion via NCalc's stack.
    /// </remarks>
    public void SetCalculatedField(string name, object? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        _fieldsLookup.Set(name, value);
    }

    /// <summary>Resets the group accumulator (called on group boundary).</summary>
    public void ResetGroup() { _fieldAggregates.Remove(CurrentGroupRows); CurrentGroupRows.Clear(); }

    /// <summary>Opens an empty nested group before its first row is committed.</summary>
    public void BeginGroup(string name, object? key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _groups.Add(new GroupExpressionScope(name, key));
        _selectedGroup = null;
        GroupKey = key;
    }

    /// <summary>Replaces the selected group's rows for evaluation of a complete group instance.
    /// Use on a planning context before evaluating group filters, sorts or group variables.</summary>
    public void PrimeGroupScope(IEnumerable<IEnumerable<KeyValuePair<string, object?>>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var target = CurrentGroupRows;
        _fieldAggregates.Remove(target);
        target.Clear();
        foreach (var row in rows)
        {
            CancellationToken.ThrowIfCancellationRequested();
            var snapshot = new DictionaryLookup();
            foreach (var pair in row) snapshot.Set(pair.Key, pair.Value);
            target.Add(snapshot);
        }
    }

    /// <summary>Closes only the innermost group, preserving its ancestors' accumulated rows.</summary>
    public void EndGroup()
    {
        if (_groups.Count == 0) throw new InvalidOperationException("Não há grupo aberto para encerrar.");
        _groups.RemoveAt(_groups.Count - 1);
        _selectedGroup = null;
        GroupKey = _groups.LastOrDefault()?.Key;
        _groupRows.Clear();
    }

    /// <summary>Temporarily selects a group's rows and key for rendering its header or footer.
    /// Dispose the returned selection before opening or closing groups.</summary>
    public IDisposable UseGroup(string name)
    {
        if (_itemScope is { } items && string.Equals(items.Name, name, StringComparison.OrdinalIgnoreCase))
            return SelectGroup(items);
        var group = _groups.LastOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"O grupo '{name}' não está aberto.", nameof(name));
        return SelectGroup(group);
    }

    /// <summary>Temporarily selects an open group by zero-based nesting depth, outermost first.
    /// This identifies a band's scope even when definitions reuse the same group name.</summary>
    public IDisposable UseGroup(int depth) => SelectGroup(_groups[depth]);

    private IDisposable SelectGroup(GroupExpressionScope group)
    {
        var previous = _selectedGroup;
        var previousKey = GroupKey;
        _selectedGroup = group;
        GroupKey = group.Key;
        return new GroupScopeSelection(() => { _selectedGroup = previous; GroupKey = previousKey; });
    }

    /// <inheritdoc/>
    public object? EvaluateGroupAggregate(string function, string expression, string groupName)
    {
        using var selection = UseGroup(groupName);
        return EvaluateAggregate(function, expression, AggregateScope.Group);
    }

    /// <inheritdoc/>
    public object? EvaluateGroupPositional(string function, string expression, string groupName)
    {
        using var selection = UseGroup(groupName);
        return EvaluatePositional(function, expression, AggregateScope.Group);
    }

    /// <summary>Resets the page accumulator (called on page break).</summary>
    public void ResetPage() { _fieldAggregates.Remove(_pageRows); _pageRows.Clear(); }

    /// <summary>Resets all accumulators (called when re-running the report for two-pass paging).</summary>
    public void ResetAll()
    {
        _fieldAggregates.Clear();
        _reportRows.Clear();
        _groupRows.Clear();
        _groups.Clear();
        _selectedGroup = null;
        GroupKey = null;
        _pageRows.Clear();
        _reportScopeOverride = null;
        foreach (var key in _fieldsLookup.Keys.ToArray())
        {
            _fieldsLookup.Remove(key);
        }
    }

    /// <summary>Pre-populates the Report aggregate scope with the full iteration row set so that
    /// report-scoped aggregates (e.g. <c>Sum(Fields.Total)</c> with no explicit scope) evaluate to
    /// the dataset grand total in any band — notably the ReportHeader and PageHeader, which render
    /// before the detail loop has committed any rows. This mirrors SSRS, where a report-scoped
    /// aggregate is the dataset total everywhere rather than a position-dependent running partial.
    /// The paginator calls this once per pass; direct-context callers that never prime keep the
    /// original incremental-history behaviour.</summary>
    public void PrimeReportScope(IEnumerable<IEnumerable<KeyValuePair<string, object?>>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var buffer = new List<DictionaryLookup>();
        foreach (var row in rows)
        {
            var snapshot = new DictionaryLookup();
            foreach (var kv in row)
            {
                snapshot.Set(kv.Key, kv.Value);
            }
            buffer.Add(snapshot);
        }
        _reportScopeOverride = buffer;
    }

    /// <summary>Replaces the live <see cref="Fields"/> values without touching the accumulators.
    /// Used internally by aggregate evaluation to walk historical rows, and externally by the
    /// paginator to probe row-derived expressions (e.g. group keys) without polluting aggregates.</summary>
    internal void SetCurrentRowNoSnapshot(DictionaryLookup row)
    {
        foreach (var key in _fieldsLookup.Keys.ToArray())
        {
            _fieldsLookup.Remove(key);
        }
        foreach (var k in row.Keys)
        {
            _fieldsLookup.Set(k, row[k]);
        }
    }

    /// <summary>Replaces the live <see cref="Fields"/> values from a key/value list — non-committing
    /// counterpart of <see cref="SetCurrentRow"/>.</summary>
    public void SetCurrentRowNoSnapshot(IEnumerable<KeyValuePair<string, object?>> row)
    {
        foreach (var key in _fieldsLookup.Keys.ToArray())
        {
            _fieldsLookup.Remove(key);
        }
        foreach (var kv in row)
        {
            _fieldsLookup.Set(kv.Key, kv.Value);
        }
    }

    /// <summary>Sets the current-row lookup of a named data source so qualified references
    /// (<c>Fields.SourceName.X</c>) can resolve. Call this whenever the paginator advances a
    /// data source (parent or child in a master-detail relationship).</summary>
    public void SetSourceCurrentRow(string sourceName, IEnumerable<KeyValuePair<string, object?>> fields)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(fields);
        if (!_sources.TryGetValue(sourceName, out var lookup))
        {
            lookup = new DictionaryLookup();
            _sources[sourceName] = lookup;
        }
        else
        {
            foreach (var k in lookup.Keys.ToArray()) lookup.Remove(k);
        }
        foreach (var kv in fields) lookup.Set(kv.Key, kv.Value);
    }

    /// <summary>Removes the current-row record for a named source (e.g. when the source's
    /// enumeration ends and no row is in scope anymore).</summary>
    public void ClearSourceCurrentRow(string sourceName)
    {
        if (_sources.TryGetValue(sourceName, out var lookup))
        {
            foreach (var k in lookup.Keys.ToArray()) lookup.Remove(k);
        }
    }

    /// <summary>The full row set of a named dataset, for cross-dataset expressions. Null when unknown.</summary>
    public IValueLookup? GetSource(string sourceName)
    {
        if (string.IsNullOrEmpty(sourceName)) return null;
        return _sources.TryGetValue(sourceName, out var lookup) ? lookup : null;
    }

    /// <inheritdoc/>
    /// <remarks>This is the master-detail "fallback" resolution: in a parent→child iteration,
    /// the paginator sets the live <see cref="Fields"/> to the child row, but users naturally
    /// drop parent fields into the detail band without qualifying them (Crystal/SSRS/FastReport
    /// designers all do this implicitly). We search the live Fields first — that's the iteration
    /// scope and therefore the most specific match — and only fall back to other sources when
    /// the field genuinely doesn't exist there.</remarks>
    public bool TryResolveUnqualifiedField(string fieldName, out object? value)
    {
        if (string.IsNullOrEmpty(fieldName))
        {
            value = null;
            return false;
        }
        if (_fieldsLookup.Contains(fieldName))
        {
            value = _fieldsLookup[fieldName];
            return true;
        }
        foreach (var lookup in _sources.Values)
        {
            if (lookup.Contains(fieldName))
            {
                value = lookup[fieldName];
                return true;
            }
        }
        value = null;
        return false;
    }

    /// <summary>Last value a named text box rendered to — SSRS <c>ReportItems!Name.Value</c>. Null when the
    /// box has not rendered yet, which is why a footer can echo the body but not the reverse.</summary>
    public object? GetReportItem(string name)
        => !string.IsNullOrEmpty(name) && _reportItems.TryGetValue(name, out var v) ? v : null;

    /// <summary>Records what a named text box rendered to, so later bands can read it. Called by the
    /// renderer as it walks the bands; ignores an empty name.</summary>
    public void SetReportItem(string name, object? value)
    {
        if (!string.IsNullOrEmpty(name))
        {
            _reportItems[name] = value;
        }
    }

    /// <summary>Computes an aggregate over the rows of a scope.</summary>
    /// <param name="function">Aggregate name — <c>Sum</c>, <c>Avg</c>, <c>Count</c>, <c>StDev</c>, …</param>
    /// <param name="expression">Evaluated once per row in scope to produce the values.</param>
    /// <param name="scope">Which buffered row set to aggregate over.</param>
    public object? EvaluateAggregate(string function, string expression, AggregateScope scope)
    {
        var rows = scope switch
        {
            AggregateScope.Report => _reportScopeOverride ?? _reportRows,
            AggregateScope.Group => CurrentGroupRows,
            AggregateScope.Page => _pageRows,
            AggregateScope.Running => CurrentGroupRows,
            _ => _reportScopeOverride ?? _reportRows,
        };
        CancellationToken.ThrowIfCancellationRequested();
        var field = Regex.Match(expression, @"^Fields[!.](?<name>[\p{L}_][\p{L}\p{N}_]*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if ((field.Success || _aggregateEligibility.GetOrAdd(expression, _evaluator.IsRowOnlyExpression)) && function.ToUpperInvariant() is "SUM" or "RUNNINGTOTAL" or "AVG" or "AVERAGE" or "COUNT")
        {
            if (scope == AggregateScope.Group && (_selectedGroup ?? _groups.LastOrDefault()) is { SequentialRows: > 0 } group)
            {
                return group.Total(function, field.Groups["name"].Value);
            }
            var cache = _fieldAggregates.GetValue(rows, _ => new(StringComparer.Ordinal));
            string key = function.ToUpperInvariant() + ":" + expression;
            if (!cache.TryGetValue(key, out var accumulator))
            {
                if (cache.Count >= 256) cache.Clear();
                cache[key] = accumulator = new FieldAggregateAccumulator();
            }
            accumulator.Append(rows, expression, field.Success ? field.Groups["name"].Value : null, function.Equals("COUNT", StringComparison.OrdinalIgnoreCase), _evaluator, this);
            return accumulator.Value(function);
        }
        return AggregateCalculator.Calculate(function, expression, rows, _evaluator, this);
    }

    /// <summary>Computes a positional function — <c>RowNumber</c>, <c>Previous</c>, <c>First</c>,
    /// <c>Last</c>, <c>CountRows</c>, <c>CountDistinct</c> — over the rows of a scope.</summary>
    public object? EvaluatePositional(string function, string expression, AggregateScope scope)
    {
        switch (function.ToUpperInvariant())
        {
            case "ROWNUMBER":
                // 1-based position: rows seen so far in the scope (incremental list — current row is last).
                return PositionList(scope).Count;
            case "COUNTROWS":
                // Total rows in scope (complete for Report via the primed override).
                if (scope == AggregateScope.Group && (_selectedGroup ?? _groups.LastOrDefault()) is { SequentialRows: > 0 } group)
                {
                    return group.SequentialRows;
                }
                return ScopeRows(scope).Count;
            case "PREVIOUS":
                return PreviousValue(expression, scope);
            default:
                return null;
        }
    }

    // Complete scope rows (Report uses the primed override) — mirrors EvaluateAggregate's selection.
    private List<DictionaryLookup> ScopeRows(AggregateScope scope) => scope switch
    {
        AggregateScope.Group or AggregateScope.Running => CurrentGroupRows,
        AggregateScope.Page => _pageRows,
        _ => _reportScopeOverride ?? _reportRows,
    };

    // Incremental list for positional functions — its Count is the current 1-based position in the scope.
    private List<DictionaryLookup> PositionList(AggregateScope scope) => scope switch
    {
        AggregateScope.Group or AggregateScope.Running => CurrentGroupRows,
        AggregateScope.Page => _pageRows,
        _ => _reportRows,
    };

    private object? PreviousValue(string expression, AggregateScope scope)
    {
        // Evaluate the expression against the row before the current one within the scope (incremental
        // list). At the first row of the scope (e.g. a group's first row) there's no previous → null.
        var rows = PositionList(scope);
        if (rows.Count < 2)
        {
            return null;
        }
        var prev = rows[rows.Count - 2];
        var live = _fieldsLookup.Keys.Select(k => new KeyValuePair<string, object?>(k, _fieldsLookup[k])).ToList();
        try
        {
            SetCurrentRowNoSnapshot(prev);
            return _evaluator.Evaluate(expression, this);
        }
        catch
        {
            return null;
        }
        finally
        {
            SetCurrentRowNoSnapshot(live);
        }
    }

    /// <summary>Registers all rows of a named dataset so cross-dataset <c>Lookup</c>/<c>LookupSet</c> can
    /// scan them. Snapshots each row (decoupled from the live source). Re-registering replaces.</summary>
    public void RegisterDataset(string name, IEnumerable<IEnumerable<KeyValuePair<string, object?>>> rows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(rows);
        var buffer = new List<DictionaryLookup>();
        foreach (var row in rows)
        {
            var snapshot = new DictionaryLookup();
            foreach (var kv in row)
            {
                snapshot.Set(kv.Key, kv.Value);
            }
            buffer.Add(snapshot);
        }
        _datasets[name] = buffer;
    }

    /// <summary>Cross-dataset lookup, backing SSRS <c>Lookup</c>/<c>LookupSet</c>.</summary>
    /// <param name="source">Key value from the current row.</param>
    /// <param name="destExpression">Evaluated per row of the target dataset to produce its key.</param>
    /// <param name="resultExpression">Evaluated on the matched row to produce the result.</param>
    /// <param name="datasetName">Dataset to search. Unknown or empty yields no match rather than an error.</param>
    /// <param name="all">True returns every match (<c>LookupSet</c>); false returns the first (<c>Lookup</c>).</param>
    public object? EvaluateLookup(object? source, string destExpression, string resultExpression, string datasetName, bool all)
    {
        if (!_datasets.TryGetValue(datasetName, out var rows) || rows.Count == 0)
        {
            return all ? Array.Empty<object?>() : null;
        }
        // Swap the live Fields with each target row to evaluate dest/result in its scope, then restore —
        // the same row-walking contract aggregates use, so it nests safely inside an outer evaluation.
        var live = _fieldsLookup.Keys.Select(k => new KeyValuePair<string, object?>(k, _fieldsLookup[k])).ToList();
        var matches = all ? new List<object?>() : null;
        try
        {
            foreach (var row in rows)
            {
                SetCurrentRowNoSnapshot(row);
                object? dest;
                try { dest = _evaluator.Evaluate(destExpression, this); }
                catch { continue; } // resilient: a row whose lookup-key expression fails is skipped, not fatal
                if (!LookupKeyEquals(source, dest))
                {
                    continue;
                }
                object? result;
                try { result = _evaluator.Evaluate(resultExpression, this); }
                catch { result = null; } // resilient: a failed result expression yields null rather than aborting the lookup
                if (!all)
                {
                    return result;
                }
                matches!.Add(result);
            }
        }
        finally
        {
            SetCurrentRowNoSnapshot(live);
        }
        return all ? matches!.ToArray() : null;
    }

    // Lookup keys match on value equality first. The cross-type fallback is restricted to NUMERIC pairs
    // (number/number across int↔double, or number↔numeric-string) so an int id in one dataset matches a
    // string id in another — the documented case — WITHOUT bool/DateTime/etc. false-matching via ToString
    // (e.g. true vs "True", or two distinct dates that format alike). null never matches.
    private static bool LookupKeyEquals(object? a, object? b)
    {
        if (a is null || b is null)
        {
            return false;
        }
        if (Equals(a, b))
        {
            return true;
        }
        return TryAsLookupNumber(a, out var na) && TryAsLookupNumber(b, out var nb) && na == nb;
    }

    private static bool TryAsLookupNumber(object value, out decimal number)
    {
        switch (value)
        {
            case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
                return true;
            case string s:
                return decimal.TryParse(s, System.Globalization.NumberStyles.Any, CultureInfo.InvariantCulture, out number);
            default:
                number = 0m;
                return false;
        }
    }
}
