using Reporting.Elements;
using System.Text.RegularExpressions;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using MatrixPlans = System.Collections.Generic.Dictionary<Reporting.Elements.ReportElement, Reporting.Layout.Internal.TablixRenderer.MatrixPlan>;

namespace Reporting.Layout;

/// <summary>Default <see cref="IReportPaginator"/> — produces a fully positioned
/// <see cref="RenderedReport"/> from a definition + data.</summary>
/// <remarks>
/// <para>Algorithm: two-pass when the report references <c>Page.Total</c>, single-pass otherwise.</para>
/// <para>Within each pass: iterate primary data source rows, detect group transitions,
/// emit Report header → Page headers → Group headers (open) → Detail (per row) →
/// Group footers (close) → Page footers → Report footer. Page break occurs when the
/// next band wouldn't fit between the page header bottom and the page footer top.</para>
/// <para><b>Thread-safety:</b> one instance may serve any number of concurrent
/// <see cref="PaginateAsync"/> calls — which it must, since the ASP.NET Core host registers it as a
/// singleton. Each call runs on its own private instance, so the per-run mutable state (the
/// evaluator holding the request's <c>Code</c> resolver, and the open-group list used to reprint
/// group headers) is never shared. Only the <see cref="ExpressionCompiler"/> is shared between
/// runs, and its parse cache is bounded and synchronized — so the cache still pays off across
/// reports. Sharing an instance is therefore the intended usage, not merely a tolerated one.</para>
/// </remarks>
public sealed partial class ReportPaginator : IReportPaginator
{
    // SHARED across runs and safe to be: the compiler's cache is bounded and synchronized, so reusing
    // one instance is both thread-safe AND the point — parsed expressions stay cached between reports.
    private readonly ExpressionCompiler _compiler;

    // PER-RUN working state. These belong to a single PaginateAsync execution, never to the instance
    // callers hold: the evaluator carries the request's Code resolver, and _repeatHeaders tracks the
    // groups currently open. See PaginateAsync for how a run gets its own instance.
    private readonly ExpressionEvaluator _evaluator;
    private readonly TemplateRenderer _templates;
    private ExpressionTest? _expressionTest;
    private CancellationToken _cancellationToken;
    private PaginationBudget _budget = new(null);
    private Action<RenderedPage>? _pageSink;
    private int _completedPages;
    private Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> _preparedSources = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReportDefinition?> _resolvedSubreports = new(StringComparer.Ordinal);


    // Currently-open groups whose header must REPRINT at the top of every continuation page
    // (GroupBand.RepeatHeaderOnNewPage), outer→inner. Maintained by OpenGroup/CloseGroup; replayed by BreakPage.
    private readonly List<GroupBand> _repeatHeaders = new();

    private readonly ExpressionFunctionRegistry? _functions;

    /// <summary>Creates a paginator.</summary>
    /// <param name="compiler">Expression compiler to reuse. Passing one shares its parse cache across runs,
    /// which is the difference between compiling every expression once and compiling it per row. Null builds
    /// a private compiler, fine for a one-off render.</param>
    public ReportPaginator(ExpressionCompiler? compiler = null)
    {
        _compiler = compiler ?? new ExpressionCompiler();
        _evaluator = new ExpressionEvaluator(_compiler);
        _templates = new TemplateRenderer(_evaluator);
    }

    /// <summary>Creates a paginator using a host-owned function registry.</summary>
    public ReportPaginator(ExpressionCompiler? compiler, ExpressionFunctionRegistry? functions) : this(compiler)
        => _functions = functions;

    private Func<string, object?[], object?>? ResolveFunctions(PaginationRequest request)
    {
        var resolver = request.ReportScriptResolver ?? request.CodeFunctionResolver;
        return (request.Functions ?? _functions)?.CreateResolver(resolver) ?? resolver;
    }

    /// <inheritdoc />
    /// <remarks>Safe to call concurrently on a shared instance — see the thread-safety note in the
    /// <see cref="ReportPaginator"/> remarks.</remarks>
    public Task<RenderedReport> PaginateAsync(PaginationRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        // THREAD-SAFETY: run on a private instance instead of mutating this one. AddReporting registers
        // the paginator as a SINGLETON, so without this every concurrent HTTP request would share the
        // evaluator (whose CodeFunctionResolver is per-request) and the repeat-header list — letting one
        // report execute another's code and corrupting group headers. The compiler, and therefore its
        // expression cache, is still shared: the run only allocates a couple of tiny wrapper objects.
        return new ReportPaginator(_compiler, _functions).ExecuteAsync(request, ct);
    }

    /// <summary>Tests an expression in the final layout pass, using the same rows, parameters and scopes as the report.</summary>
    public Task<ExpressionTestResult> TestExpressionAsync(PaginationRequest request, string elementId,
        string expression, int recordIndex = 0, bool template = false, int? measureIndex = null,
        CancellationToken cancellationToken = default, bool useElementFormat = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(recordIndex);
        var test = new ExpressionTest(elementId, expression, recordIndex, template, measureIndex, useElementFormat);
        return RunExpressionTestAsync(request, test, cancellationToken);
    }

    /// <summary>Tests the detail height binding using the nominal height actually resolved for a flow row.</summary>
    public Task<ExpressionTestResult> TestDetailHeightAsync(PaginationRequest request, int recordIndex = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(recordIndex);
        if (request.Definition.PageSetup.Labels is not null ||
            !request.Definition.Detail.PropertyExpressions.TryGetValue(nameof(DetailBand.Height), out var expression))
        {
            throw new InvalidOperationException("Testing Detail.Height requires a bound height on a flow detail.");
        }
        return RunExpressionTestAsync(request, new ExpressionTest(null, expression, recordIndex, false, null, false), cancellationToken);
    }

    private async Task<ExpressionTestResult> RunExpressionTestAsync(PaginationRequest request, ExpressionTest test, CancellationToken cancellationToken)
    {
        var run = new ReportPaginator(_compiler, _functions) { _expressionTest = test, _pageSink = _ => { } };
        await Task.Run(() => run.ExecuteAsync(request, cancellationToken), cancellationToken).ConfigureAwait(false);
        return test.Result();
    }

    private async Task<RenderedReport> ExecuteAsync(PaginationRequest request, CancellationToken ct)
    {
        _budget = new PaginationBudget(request.Limits);
        ct.ThrowIfCancellationRequested();
        ValidatePageSetup(request.Definition);
        ValidateLayoutExpressions(request, ct);
        _cancellationToken = ct;
        // Opt-in: wire the report's Code.X(...) resolver (null unless the host enabled it).
        _evaluator.CodeFunctionResolver = ResolveFunctions(request);
        if (_expressionTest is null && TryGetSequentialSource(request) is { } source)
        {
            using var layout = Reporting.Diagnostics.ReportTelemetry.Start("layout", ct);
            await using var reader = ReadSequentialRows(source, ct).GetAsyncEnumerator(ct);
            var pages = await ExecutePassAsync(request, [], _preparedSources,
                request.Measurer ?? new AverageWidthTextMeasurer(), 0, reader).ConfigureAwait(false);
            var report = new RenderedReport(request.Definition.Name, new(pages)) { Diagnostics = InspectLimitations(request.Definition) };
            layout.Complete();
            return report;
        }

        var allSources = await MaterializeAsync(request, ct).ConfigureAwait(false);

        ct.ThrowIfCancellationRequested();
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("layout", ct);
        var result = ExecutePrepared(request, allSources, ct);
        operation.Complete();
        return result;
    }

    private RenderedReport ExecutePrepared(PaginationRequest request,
        Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ValidatePageSetup(request.Definition);
        _cancellationToken = ct;
        _evaluator.CodeFunctionResolver = ResolveFunctions(request);
        allSources = PrepareDataSets(request, allSources);
        _preparedSources = allSources;
        var measurer = request.Measurer ?? new AverageWidthTextMeasurer();
        var iterationRows = BuildIterationRows(request, allSources);
        // The root run already walks every inline and resolved subreport, and RenderSubreport discards a child run's
        // diagnostics; inspecting again per subreport instance would repeat the reflection walk for every row.
        var diagnostics = request.SubreportDepth == 0
            ? InspectLimitations(request.Definition)
            : EquatableArray<PaginationDiagnostic>.Empty;
        var test = _expressionTest;
        bool twoPass = UsesTotalPages(request.Definition) || UsesLastPageGating(request.Definition)
            || (test is not null && ReferencesPageTotal(test.Expression));
        var finalSink = _pageSink;
        // The counting pass releases each completed page instead of retaining a second document.
        if (twoPass)
        {
            _pageSink = _ => { };
            _expressionTest = null;
        }
        var firstPass = ExecutePass(request, iterationRows, allSources, measurer, totalPagesHint: 0);
        int totalPages = _completedPages;
        _pageSink = finalSink;
        // A second pass is needed when an expression references Page.Total/TotalPages (so the count must be
        // known), OR when a page header/footer must be suppressed on the last page (PrintOnLastPage=false) —
        // the last page can't be identified during the forward-only first pass, only its total count can.
        if (!twoPass)
        {
            return new RenderedReport(request.Definition.Name, new EquatableArray<RenderedPage>(firstPass.ToArray())) { Diagnostics = diagnostics };
        }
        _expressionTest = test;
        var secondPass = ExecutePass(request, iterationRows, allSources, measurer, totalPagesHint: totalPages);
        return new RenderedReport(request.Definition.Name, new EquatableArray<RenderedPage>(secondPass.ToArray())) { Diagnostics = diagnostics };
    }

    /// <summary>Pre-materializes the required data sources' rows (so sub-detail bands can
    /// iterate them in-memory).
    /// <para>Every source is read EXACTLY ONCE here; <see cref="BuildIterationRows"/> then works off that
    /// snapshot. It used to re-read the primary (and, in master-detail, the child) on its own, which meant a
    /// SQL-backed report issued the same query twice — four times for master-detail — and held two copies of
    /// the same rows in memory.</para></summary>
    private async Task<Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>>
        MaterializeAsync(PaginationRequest request, CancellationToken ct)
    {
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("data", ct);
        var allSources = new Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var name in RequiredSources(request))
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

    // Resolves an RDL language tag (e.g. "en-US") to a culture; an unknown/blank tag yields null so the
    // expression context keeps its default culture instead of throwing. predefinedOnly:true rejects phantom
    // cultures deterministically (ICU and NLS alike) — a creatable-but-uninitialized tag like "qaa" would
    // otherwise pass here and crash a later ToString(format, culture). So only real cultures get through.
    private static System.Globalization.CultureInfo? TryGetCulture(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return null;
        try { return System.Globalization.CultureInfo.GetCultureInfo(language, predefinedOnly: true); }
        catch (System.Globalization.CultureNotFoundException) { return null; }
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

    /// <summary>Emits one or more sub-detail bands after the parent Detail. Each sub-detail
    /// resolves its <c>DataMember</c> first as a relation declared on the parent's source
    /// (master-detail by name), then falls back to a registered data source. Header runs once
    /// before the first child row, the sub-detail's elements once per child, footer once after.</summary>
    private void EmitSubDetails(
        Reporting.Common.EquatableArray<Reporting.Bands.SubDetailBand> subDetails,
        IReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>? sourceRows,
        Reporting.Data.DataSourceDefinition? primaryDef,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        PageAccumulator page,
        BandRenderer bandRenderer,
        ReportExpressionContext ctx,
        ReportDefinition def,
        string? primarySourceName,
        IReadOnlyList<KeyValuePair<string, object?>> parentRow)
    {
        foreach (var sub in subDetails)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!sub.Visible && !sub.PropertyExpressions.ContainsKey(nameof(IBand.Visible))) continue;

            // Resolve sub-detail rows: relation first, then plain source.
            string? childSourceName = null;
            string? childFieldName = null;
            string? parentFieldName = null;
            if (primaryDef is not null)
            {
                foreach (var r in primaryDef.Relations)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    if (string.Equals(r.Name, sub.DataMember, StringComparison.Ordinal))
                    {
                        childSourceName = r.ChildSource;
                        childFieldName = r.ChildField;
                        parentFieldName = r.ParentField;
                        break;
                    }
                }
            }
            if (childSourceName is null && allSources.ContainsKey(sub.DataMember))
            {
                childSourceName = sub.DataMember;
            }
            if (childSourceName is null || !allSources.TryGetValue(childSourceName, out var allChildRows))
            {
                continue; // unknown data member — nothing to iterate
            }

            // Filter children when this is a relation-bound sub-band.
            List<IReadOnlyList<KeyValuePair<string, object?>>> matchedChildren;
            if (parentFieldName is not null && childFieldName is not null)
            {
                var parentKey = ValueOf(parentRow, parentFieldName);
                matchedChildren = new List<IReadOnlyList<KeyValuePair<string, object?>>>(allChildRows.Count);
                foreach (var row in allChildRows)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    if (KeysMatch(parentKey, ValueOf(row, childFieldName))) matchedChildren.Add(row);
                }
            }
            else
            {
                matchedChildren = new List<IReadOnlyList<KeyValuePair<string, object?>>>(allChildRows);
            }

            var filtered = ApplyFilterAndSort(matchedChildren.Select(row => new IterationRow(row)).ToList(),
                sub.FilterExpression, sub.SortExpressions, ctx, childSourceName);
            matchedChildren = filtered.Select(row => row.Fields).ToList();
            ctx.SetCurrentRowNoSnapshot(parentRow);
            if (matchedChildren.Count == 0 && !string.IsNullOrWhiteSpace(sub.NoRowsMessage))
            {
                var empty = new DetailBand(sub.Height, new Reporting.Common.EquatableArray<ReportElement>([
                    new TextBoxElement { Bounds = new Rectangle(Unit.Zero, Unit.Zero, def.PageSetup.ContentWidth, sub.Height), Expression = sub.NoRowsMessage }]));
                var height = bandRenderer.Measure(empty, ctx);
                EnsureRoom(page, height, def, bandRenderer, ctx);
                var layout = bandRenderer.Render(empty, page.Origin, ctx, width: page.ColumnWidth);
                page.Emit(layout.Primitives, layout.Height);
            }
            if (matchedChildren.Count == 0 && !sub.PrintIfEmpty) continue;

            // Header (renders once before child rows).
            if (sub.Header is { } header && IsBandVisible(header, ctx))
            {
                var hh = bandRenderer.MeasureAndPrepareMatrices(header, ctx, out var matrixPlans);
                EnsureRoom(page, hh, def, bandRenderer, ctx);
                var hl = bandRenderer.Render(header, page.Origin, ctx, matrixPlans, width: page.ColumnWidth);
                page.Emit(hl.Primitives, hl.Height);
            }

            // For each child row: set source context + live Fields + render the sub-detail
            // elements via a transient DetailBand (BandRenderer's existing path).
            var transient = new DetailBand(sub.Height, sub.Elements, sub.Visible, sub.PropertyExpressions, BackgroundColor: sub.BackgroundColor);
            foreach (var childRow in matchedChildren)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                ctx.SetCurrentRowNoSnapshot(childRow);
                ctx.SetSourceCurrentRow(childSourceName, childRow);
                if (!IsBandVisible(transient, ctx)) continue;
                // Parent stays available via Fields.<Parent>.X (already published).
                var dh = bandRenderer.MeasureAndPrepareMatrices(transient, ctx, out var matrixPlans);
                EnsureRoom(page, dh, def, bandRenderer, ctx);
                var dl = bandRenderer.Render(transient, page.Origin, ctx, matrixPlans, width: page.ColumnWidth);
                page.Emit(dl.Primitives, dl.Height);
            }

            // Restore parent row before rendering footer so its expressions see parent data.
            ctx.SetCurrentRowNoSnapshot(parentRow);
            if (primarySourceName is not null) ctx.SetSourceCurrentRow(primarySourceName, parentRow);

            // Footer (renders once after child rows).
            if (sub.Footer is { } footer && IsBandVisible(footer, ctx))
            {
                var fh = bandRenderer.MeasureAndPrepareMatrices(footer, ctx, out var matrixPlans);
                EnsureRoom(page, fh, def, bandRenderer, ctx);
                var fl = bandRenderer.Render(footer, page.Origin, ctx, matrixPlans, width: page.ColumnWidth);
                page.Emit(fl.Primitives, fl.Height);
            }
        }
    }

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

    private List<RenderedPage> ExecutePass(
        PaginationRequest request,
        IReadOnlyList<IterationRow> rows,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        ITextMeasurer measurer,
        int totalPagesHint)
        // A prepared pass uses indexed rows and always completes synchronously, including nested group measurement.
        => ExecutePassAsync(request, rows, allSources, measurer, totalPagesHint, null).GetAwaiter().GetResult();

    private async ValueTask<List<RenderedPage>> ExecutePassAsync(
        PaginationRequest request,
        IReadOnlyList<IterationRow> rows,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        ITextMeasurer measurer,
        int totalPagesHint,
        IAsyncEnumerator<IterationRow>? reader)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        var def = request.Definition;
        // RDL <Report><Language> (carried in Metadata["Language"]) sets the report's culture, driving
        // Format/FormatDateTime/Style.Format. Opt-in: absent or invalid → null → the context's default culture.
        var culture = def.Metadata.TryGetValue("Language", out var lang) ? TryGetCulture(lang) : null;
        var ctx = _planningContext ?? new ReportExpressionContext(_evaluator, culture) { CancellationToken = _cancellationToken };
        ApplyParameters(ctx, request);
        ctx.PrimeReportScope((_reportScopeRows ?? rows).Select(row => row.Fields));
        InitializeVariables(ctx, def);
        if (_initialVariableValues is not null)
            foreach (var pair in _initialVariableValues) ctx.VariablesStore.Set(pair.Key, pair.Value);
        ctx.TotalPages = totalPagesHint;
        ctx.ReportName = def.Name ?? string.Empty; // RDL Globals!ReportName

        // Expose every dataset's full rows for cross-dataset Lookup/LookupSet (SSRS-style).
        foreach (var (sourceName, sourceRows) in allSources)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            ctx.RegisterDataset(sourceName, sourceRows);
        }

        var primarySourceName = def.Detail.DataSetName;
        // Look up the parent's DataSourceDefinition so EmitSubDetails can resolve relations
        // by name (e.g. "PedidosDeCliente" → ChildSource=Pedidos, ChildField=cliente_id).
        var primaryDef = primarySourceName is null
            ? null
            : request.Definition.DataSources.FirstOrDefault(d =>
                string.Equals(d.Name, primarySourceName, StringComparison.Ordinal));

        // Dataset filters already ran before building relationships. Detail filters stay local.
        rows = ApplyFilterAndSort(rows, def.Detail.FilterExpression, def.Detail.SortExpressions,
                                   ctx, primarySourceName);

        if (def.Groups.Any(group => !string.IsNullOrWhiteSpace(group.FilterExpression) || group.SortExpressions.Count > 0))
        {
            ctx.PrimeReportScope((_reportScopeRows ?? rows).Select(row => row.Fields));
            rows = ApplyGroupFiltersAndSorts(rows, def, ctx);
        }

        // Prime the Report aggregate scope with the full (filtered/sorted) row set so report-scoped
        // aggregates — Sum/Avg/Count/Min/Max with no explicit scope — resolve to the dataset grand
        // total in EVERY band, including the ReportHeader and PageHeader that render before the
        // detail loop accumulates anything. The report footer sees the identical row set, so its
        // totals are unchanged; this only fixes the previously-empty header/early-band case.
        ctx.PrimeReportScope((_reportScopeRows ?? rows).Select(r => r.Fields));

        // Pre-flatten the named-style BasedOn chains once (independent of row data) so per-element resolution is O(1).
        var namedStyles = def.NamedStyles.Count > 0 ? StyleResolver.FlattenNamedStyles(def.NamedStyles) : null;
        var bandRenderer = new BandRenderer(_evaluator, _templates, measurer, allSources,
            ResolveDefaultRegionSource(def, request.PrimaryDataSource, request.DataSources.Names),
            renderSubreport: (sub, subBounds, subCtx) => RenderSubreport(sub, subBounds, subCtx, request, measurer),
            mapTileResolver: request.MapTileResolver,
            namedStyles: namedStyles, cancellationToken: _cancellationToken,
            masterMatrices: new MasterMatrixScope(def, allSources, _cancellationToken),
            expressionTest: _expressionTest);
        var page = new PageAccumulator(def.PageSetup, _budget, _cancellationToken, _pageSink, _measurementLimit);

        var pageHeaderHeight = def.PageHeader is { } header && IsBandVisible(header, ctx) ? header.Height : Unit.Zero;
        SetContentBottom(def, page, ctx);

        // Page 1 starts with the Report Header (banner that appears only once), followed by the Page Header
        // (which repeats on every subsequent page break too). A Report Header taller than a column — e.g. a
        // large crosstab placed here to render ONCE — is split element-by-element across pages (its matrix
        // paginates by row) instead of overflowing.
        if (def.ReportHeader is { } reportHeader && IsBandVisible(reportHeader, ctx))
        {
            var height = bandRenderer.MeasureAndPrepareMatrices(reportHeader, ctx, out var headerPlans);
            if (height > page.FullColumnHeight || reportHeader.Elements.Any(IsColumnTilingMatrix))
            {
                EmitPageHeader(def, page, bandRenderer, ctx);
                EmitBandSplit(reportHeader, page, bandRenderer, ctx, def, height, headerPlans);
            }
            else
            {
                var layout = bandRenderer.Render(reportHeader, page.Origin, ctx, headerPlans, width: def.PageSetup.ContentWidth);
                page.Emit(layout.Primitives, layout.Height);
                EmitPageHeader(def, page, bandRenderer, ctx);
            }
        }
        else
        {
            EmitPageHeader(def, page, bandRenderer, ctx);
        }
        page.MarkColumnTop(); // snake columns begin below the report/page header

        // Iterate rows with group detection
        // No group is open at the start of a pass. Still required after the per-run isolation of
        // PaginateAsync: a two-pass run (Page.Total / PrintOnLastPage) calls ExecutePass TWICE on the
        // same instance, so the second pass must not inherit the first pass's open groups.
        _repeatHeaders.Clear();
        var openGroupInstances = new object?[def.Groups.Count];
        var groupOpen = new bool[def.Groups.Count];
        var newKeys = new object?[def.Groups.Count];
        IReadOnlyList<KeyValuePair<string, object?>>? lastCommittedRow = null;

        // RDL Detail.PageBreak.Start / StartAndEnd → break BEFORE the first detail iteration.
        // We hold the break until just before the first row so it only fires when there's
        // actually data; on empty data sets we fall through to NoRowsMessage instead.
        var detail = def.Detail;
        var heightBinding = def.PageSetup.Labels is null ? detail.PropertyExpressions.GetValueOrDefault(nameof(DetailBand.Height)) : null;
        bool emittedDetail = false;
        bool detailBreakStartPending = (detail.Visible || detail.PropertyExpressions.ContainsKey(nameof(IBand.Visible))) && detail.PageBreak is PageBreak.Start or PageBreak.StartAndEnd;
        void StartDetailSection()
        {
            if (page.CurrentY > def.PageSetup.Margins.Top + pageHeaderHeight)
                BreakPage(def, page, bandRenderer, ctx);
            detailBreakStartPending = false;
        }

        int rowIndex = 0;
        for (; reader is null ? rowIndex < rows.Count : await reader.MoveNextAsync().ConfigureAwait(false); rowIndex++)
        {
            var iteration = reader?.Current ?? rows[rowIndex];
            _cancellationToken.ThrowIfCancellationRequested();
            // Unconditional sections start before group headers, as in existing definitions.
            if (detailBreakStartPending && !detail.PropertyExpressions.ContainsKey(nameof(IBand.Visible)))
            {
                StartDetailSection();
            }

            var row = iteration.Fields;
            ctx.PageNumber = page.PageNumber + _pageNumberOffset;

            // Master-detail / multi-source: publish every related source's current row before
            // any expression touches the context. Group keys and detail-band templates can use
            // {Fields.<ParentSource>.<field>} from here on. Updates happen on EVERY iteration
            // so the parent context tracks the iteration cursor correctly (Crystal/SSRS semantic).
            if (iteration.SourceRows is { Count: > 0 } sourceRows)
            {
                foreach (var kv in sourceRows)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    ctx.SetSourceCurrentRow(kv.Key, kv.Value);
                }
            }

            // Phase 1: probe the new row's group keys WITHOUT committing it to the accumulator
            // (so any group footer we emit reflects the closing group's totals, not the new row).
            ctx.SetCurrentRowNoSnapshot(row);
            for (int g = 0; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                newKeys[g] = _evaluator.Evaluate(def.Groups[g].GroupExpression, ctx);
            }

            // Phase 2: close groups whose key changed (outermost-changed inward), in reverse order.
            // Before closing, restore the last committed row so the footer sees the *closing*
            // group's data — not the next row that triggered the close.
            bool willClose = false;
            for (int g = 0; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (groupOpen[g] && !Equals(openGroupInstances[g], iteration.GroupInstances?[g] ?? newKeys[g]))
                {
                    willClose = true;
                    break;
                }
            }
            if (willClose && lastCommittedRow is not null)
            {
                ctx.SetCurrentRowNoSnapshot(lastCommittedRow);
            }
            for (int g = 0; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (groupOpen[g] && !Equals(openGroupInstances[g], iteration.GroupInstances?[g] ?? newKeys[g]))
                {
                    for (int inner = def.Groups.Count - 1; inner >= g; inner--)
                    {
                        _cancellationToken.ThrowIfCancellationRequested();
                        if (groupOpen[inner])
                        {
                            CloseGroup(def.Groups[inner], page, bandRenderer, ctx, def, inner);
                            groupOpen[inner] = false;
                            ctx.EndGroup();
                        }
                    }
                    break;
                }
            }

            // Open each new accumulator before committing, so ancestors and descendants
            // receive the same first-row snapshot. Headers select their own scope below.
            for (int g = 0; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (!groupOpen[g]) ctx.BeginGroup(def.Groups[g].Name, newKeys[g]);
            }
            // Phase 3: commit the new row to accumulators (group/page/report).
            // A sequential listing has no history-dependent expressions. Its live fields were set above.
            if (reader is null) ctx.SetCurrentRow(row);
            // Re-assert source contexts after SetCurrentRow (in case the SetCurrentRow path
            // touched shared lookups). The unqualified {Fields.id} continues to use the
            // active source via the regular Fields path — no breaking change.
            if (iteration.SourceRows is { Count: > 0 } again)
            {
                foreach (var kv in again)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    ctx.SetSourceCurrentRow(kv.Key, kv.Value);
                }
            }
            else if (primarySourceName is not null)
            {
                ctx.SetSourceCurrentRow(primarySourceName, row);
            }
            // RDL CalculatedFields: evaluate each expression with the row in scope and
            // inject the result into Fields under the calculated field's name. Earlier
            // calcs are visible to later ones (sequential evaluation).
            if (primaryDef is not null) BindCalculatedFields(ctx, primaryDef);
            lastCommittedRow = row;

            // Phase 4: open groups that aren't yet open.
            for (int g = 0; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (!groupOpen[g])
                {
                    // RDL-style PageBreak unifies NewPageBefore + the new enum. Start /
                    // StartAndEnd / Between → break before this group instance opens.
                    var brk = def.Groups[g].EffectivePageBreak();
                    if ((brk == PageBreak.Start || brk == PageBreak.StartAndEnd || brk == PageBreak.Between)
                        && page.CurrentY > def.PageSetup.Margins.Top + pageHeaderHeight)
                    {
                        BreakPage(def, page, bandRenderer, ctx);
                    }
                    if (_ancestorContext is not null && g < _measurementGroupDepth)
                        ctx.CopyGroupState(_ancestorContext, g);
                    else
                        EvaluateGroupVariables(ctx, def.Groups[g], g);
                    if (!_measuringGroup && def.Groups[g].KeepTogether && !page.AtColumnTop)
                    {
                        var height = MeasureWholeGroup(request, rows, rowIndex, g, newKeys, ctx,
                            page.FullColumnHeight, page.ColumnWidth, measurer);
                        var repeatedHeight = Unit.Zero;
                        foreach (var ancestor in _repeatHeaders)
                        {
                            using var scope = ctx.UseGroup(ancestor.Name);
                            if (ancestor.Header is not null) repeatedHeight += bandRenderer.Measure(ancestor.Header, ctx);
                        }
                        // Oversized groups flow normally; never move them repeatedly in search of a fit.
                        if (height <= page.FullColumnHeight - repeatedHeight && !page.Fits(height)
                            && !page.AdvanceColumn())
                        {
                            BreakPage(def, page, bandRenderer, ctx);
                        }
                    }
                    OpenGroup(def.Groups[g], page, bandRenderer, ctx, def, g);
                    groupOpen[g] = true;
                    openGroupInstances[g] = iteration.GroupInstances?[g] ?? newKeys[g];
                }
            }
            ctx.GroupKey = def.Groups.Count > 0 ? newKeys[def.Groups.Count - 1] : null;

            _variables!.Evaluate(_evaluator, ctx, variable => variable.Scope == Reporting.Parameters.VariableScope.Row, ctx.VariablesStore.Set, _cancellationToken);

            // Phase 5: emit the detail band. A band taller than a full column can never fit even on a fresh
            // page, so it is split element-by-element across pages/columns (each element stays whole — text is
            // not cut mid-line in this static engine); otherwise it's placed as one unit on the page it fits.
            // Visibility affects output only. The current record already belongs to its aggregates.
            if (!IsBandVisible(detail, ctx)) continue;
            if (detailBreakStartPending) StartDetailSection();
            emittedDetail = true;
            if (def.PageSetup.Labels is { } labels)
            {
                EmitLabel(detail, labels, page, bandRenderer, ctx, def);
            }
            else
            {
                var occurrence = heightBinding is null ? detail : detail with { Height = DetailHeightExpression.Evaluate(heightBinding, _evaluator, ctx) };
                if (_expressionTest is { TestsDetailHeight: true } heightTest)
                {
                    heightTest.ObserveDetailHeight(occurrence.Height, ctx);
                }
                EmitFlowBand(occurrence, page, bandRenderer, ctx, def);
            }

            // Phase 6: emit every declared sub-detail band — each one runs a nested loop over
            // its own DataMember (relation name or registered source). The parent context
            // stays in scope so {Fields.<Parent>.X} keeps resolving inside the child rows.
            if (detail.SubDetails.Count > 0)
            {
                EmitSubDetails(detail.SubDetails, iteration.SourceRows, primaryDef,
                               allSources, page, bandRenderer, ctx, def, primarySourceName, row);
                // After sub-details finish, the live "Fields" was overwritten by the last
                // child row — put the parent row back so subsequent groups/footers/aggregates
                // see the parent values (and not a stale child).
                ctx.SetCurrentRowNoSnapshot(row);
                if (primarySourceName is not null) ctx.SetSourceCurrentRow(primarySourceName, row);
            }
        }

        if (rowIndex == 0 && !string.IsNullOrEmpty(detail.NoRowsMessage) && IsBandVisible(detail, ctx))
        {
            var msgBand = BuildNoRowsBand(def, detail.NoRowsMessage);
            EnsureRoom(page, msgBand.Height, def, bandRenderer, ctx);
            var layout = bandRenderer.Render(msgBand, page.Origin, ctx, width: page.ColumnWidth);
            page.Emit(layout.Primitives, layout.Height);
        }

        // Close remaining groups (outermost last)
        for (int inner = def.Groups.Count - 1; inner >= 0; inner--)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (groupOpen[inner])
            {
                CloseGroup(def.Groups[inner], page, bandRenderer, ctx, def, inner);
                groupOpen[inner] = false;
                ctx.EndGroup();
            }
        }

        // RDL Detail.PageBreak.End / StartAndEnd → break AFTER the last detail row.
        if ((def.Detail.PageBreak == PageBreak.End || def.Detail.PageBreak == PageBreak.StartAndEnd)
            && emittedDetail)
        {
            BreakPage(def, page, bandRenderer, ctx);
        }

        // Report footer
        if (def.ReportFooter is { } reportFooter && IsBandVisible(reportFooter, ctx))
        {
            // RDL ReportFooter.PageBreak.Start / StartAndEnd → footer on its own page.
            if ((reportFooter.PageBreak == PageBreak.Start || reportFooter.PageBreak == PageBreak.StartAndEnd)
                && page.CurrentY > def.PageSetup.Margins.Top + pageHeaderHeight)
            {
                BreakPage(def, page, bandRenderer, ctx);
            }
            EmitFlowBand(reportFooter, page, bandRenderer, ctx, def);
        }

        EmitPageFooter(def, page, bandRenderer, ctx);
        _completedHeight = page.CurrentY - def.PageSetup.Margins.Top;
        page.Flush();

        _completedPages = page.PageNumber - 1;
        return page.Pages.ToList();
    }

    /// <summary>Synthesizes a single-row DetailBand containing a centered Label with the
    /// configured NoRowsMessage. Width spans the body area; height is sized so the message
    /// is visually prominent (matches Crystal / SSRS conventions where the message takes
    /// the place the data would occupy).</summary>
    private static DetailBand BuildNoRowsBand(ReportDefinition def, string message)
    {
        var body = def.PageSetup.PageWidth - def.PageSetup.Margins.Left - def.PageSetup.Margins.Right;
        var height = Unit.FromMm(12);
        var label = new Elements.LabelElement
        {
            Text = message,
            Bounds = new Geometry.Rectangle(Unit.Zero, Unit.Zero, body, height),
            Style = Styling.Style.Default with
            {
                HorizontalAlignment = Styling.HorizontalAlignment.Center,
                VerticalAlignment = Styling.VerticalAlignment.Middle,
            },
        };
        return new DetailBand(height, new Reporting.Common.EquatableArray<Elements.ReportElement>(new[] { (Elements.ReportElement)label }));
    }

    private void OpenGroup(GroupBand group, PageAccumulator page, BandRenderer renderer,
        ReportExpressionContext ctx, ReportDefinition def, int depth)
    {
        if (group.Header is null)
        {
            return;
        }
        using var selection = ctx.UseGroup(depth);
        if (!IsBandVisible(group, ctx) || !IsBandVisible(group.Header, ctx)) return;
        EnsureRoom(page, renderer.MeasureAndPrepareMatrices(group.Header, ctx, out var matrixPlans), def, renderer, ctx);
        var layout = renderer.Render(group.Header, page.Origin, ctx, matrixPlans, width: page.ColumnWidth);
        page.Emit(layout.Primitives, layout.Height);
        // Register AFTER the first emission (so the EnsureRoom above can't reprint a not-yet-emitted header).
        if (group.RepeatHeaderOnNewPage)
        {
            _repeatHeaders.Add(group);
        }
    }

    private void CloseGroup(GroupBand group, PageAccumulator page, BandRenderer renderer,
        ReportExpressionContext ctx, ReportDefinition def, int depth)
    {
        // The group is closing — stop reprinting its header (regardless of whether it has a footer).
        _repeatHeaders.Remove(group);
        using var selection = ctx.UseGroup(depth);
        if (!IsBandVisible(group, ctx)) return;
        if (group.Footer is not null && IsBandVisible(group.Footer, ctx))
        {
            EnsureRoom(page, renderer.MeasureAndPrepareMatrices(group.Footer, ctx, out var matrixPlans), def, renderer, ctx);
            var layout = renderer.Render(group.Footer, page.Origin, ctx, matrixPlans, width: page.ColumnWidth);
            page.Emit(layout.Primitives, layout.Height);
        }

        // RDL PageBreak End/StartAndEnd/Between → break after this group instance closes.
        var brk = group.EffectivePageBreak();
        if (brk == PageBreak.End || brk == PageBreak.StartAndEnd || brk == PageBreak.Between)
        {
            BreakPage(def, page, renderer, ctx);
        }
    }

    private void EmitLabel(DetailBand detail, Reporting.Paper.LabelLayout labels, PageAccumulator page,
        BandRenderer renderer, ReportExpressionContext ctx, ReportDefinition definition)
    {
        var gap = page.PreviousWasLabel ? labels.RowSpacing : Unit.Zero;
        if ((long)gap.Mils + labels.Height.Mils > page.RemainingInColumn.Mils)
        {
            if (page.FullColumnHeight < labels.Height || !page.AdvanceColumn())
            {
                BreakPage(definition, page, renderer, ctx);
            }
            gap = Unit.Zero;
        }
        if (!page.Fits(labels.Height))
        {
            throw new InvalidOperationException("The label height exceeds the space available below the page headers.");
        }

        var origin = new Point(page.Origin.X, page.CurrentY + gap);
        var cell = new Rectangle(origin.X, origin.Y, page.ColumnWidth, labels.Height);
        var layout = renderer.Render(detail, origin, ctx, width: page.ColumnWidth);
        page.Emit(layout.Primitives.Select(p => ClipToLabel(p, cell)), labels.Height + gap, isLabel: true);
    }

    private static LayoutPrimitive ClipToLabel(LayoutPrimitive primitive, Rectangle cell)
    {
        if (primitive.ClipBounds is null)
        {
            return primitive with { ClipBounds = cell };
        }
        return primitive with
        {
            AdditionalClips = new EquatableArray<CanvasClip>([.. primitive.AdditionalClips, new CanvasClip(cell, Unit.Zero)])
        };
    }

    private bool IsBandVisible(IBand band, IReportExpressionContext context)
        => band.PropertyExpressions.TryGetValue(nameof(IBand.Visible), out var expression)
            ? _evaluator.Evaluate<bool>(expression, context)
            : band.Visible;

    private void EmitFlowBand(IBand band, PageAccumulator page, BandRenderer renderer,
        ReportExpressionContext ctx, ReportDefinition definition)
    {
        var height = renderer.MeasureAndPrepareMatrices(band, ctx, out var plans);
        if (height > page.FullColumnHeight || band.Elements.Any(IsColumnTilingMatrix))
        {
            EmitBandSplit(band, page, renderer, ctx, definition, height, plans);
            return;
        }
        EnsureRoom(page, height, definition, renderer, ctx);
        var layout = renderer.Render(band, page.Origin, ctx, plans, width: page.ColumnWidth);
        page.Emit(layout.Primitives, layout.Height);
    }

    /// <summary>A matrix that opts into horizontal column tiling (<see cref="Elements.TablixElement.MinColumnWidth"/>
    /// set, and not KeepTogether). Such a matrix is always routed through the splitting path so
    /// <see cref="EmitTablixSliced"/> can tile its columns — even when it fits the page vertically — since a
    /// wide-but-short matrix would otherwise just squeeze its columns thinner instead of tiling.</summary>
    private static bool IsColumnTilingMatrix(Elements.ReportElement el)
        => el is Elements.TablixElement t && t.MinColumnWidth > Unit.Zero && BandRenderer.CanPaginateTablix(t);

    /// <summary>Emits a band taller than a full column by splitting it ELEMENT-BY-ELEMENT across pages/columns:
    /// each element is placed whole on the page where it fits (never cut mid-element — text is not line-split in
    /// this static engine, which keeps VerticalAlignment well-defined). Elements are cut on a clean horizontal
    /// line (top-to-bottom order). A single element taller than a whole column is emitted alone on its own page
    /// so pagination always makes progress and terminates.</summary>
    private void EmitBandSplit(IBand band, PageAccumulator page, BandRenderer renderer,
        ReportExpressionContext ctx, ReportDefinition def, Unit bandTarget, MatrixPlans? matrixPlans)
    {
        var remaining = band.Elements
            .Select(element => element.PropertyExpressions.Count == 0 ? element : renderer.ApplyPropertyExpressions(element, ctx) with { PropertyExpressions = default })
            .Where(element => element.Visible)
            .OrderBy(element => element.Bounds.Y.Mils)
            .ToList();
        Unit sliceTop = Unit.Zero; // band-space Y where the current slice begins; maps to the page's current Y
        Unit reached = Unit.Zero;  // band-space Y of the lowest content emitted so far (== contentExtent at the end)

        while (remaining.Count > 0)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (page.RemainingInColumn <= Unit.Zero)
            {
                BreakOrAdvance(page, def, renderer, ctx);
            }
            var available = page.RemainingInColumn;
            var slice = new List<Elements.ReportElement>();
            Unit sliceBottom = sliceTop;
            foreach (var el in remaining)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var elemBottom = renderer.EffectiveElementBottom(el, ctx, matrixPlans);
                // A column-tiling matrix is never placed "whole" — it must go to the lone EmitTablixSliced path so
                // its columns can tile, even when it fits the page vertically.
                if (elemBottom - sliceTop <= available && !IsColumnTilingMatrix(el))
                {
                    slice.Add(el);
                    if (elemBottom > sliceBottom)
                    {
                        sliceBottom = elemBottom;
                    }
                }
                else
                {
                    break; // this element and everything below it spill to the next slice
                }
            }

            if (slice.Count == 0)
            {
                // Nothing fits whole in the room left. A Tablix (matrix or flat) too tall to place whole paginates
                // BY ROW — filling the remaining space and reprinting its header on each continuation page (SSRS /
                // XtraReports) — instead of overflowing. Any OTHER lone element that can't fit overflows alone only
                // at the column top (text isn't line-split here); otherwise we break to a fresh column and retry.
                var lone = remaining[0];
                var emitted = false;
                if (BandRenderer.CanPaginateTablix(lone))
                {
                    EmitTablixSliced(band, (Elements.TablixElement)lone, page, renderer, ctx, def, matrixPlans);
                    emitted = true;
                }
                else if (page.AtColumnTop)
                {
                    var loneOrigin = new Point(page.Origin.X, page.CurrentY - sliceTop);
                    var elementFragmentHeight = renderer.EffectiveElementBottom(lone, ctx, matrixPlans) - sliceTop;
                    var elementFragment = renderer.RenderElements([lone], loneOrigin, ctx, matrixPlans);
                    page.Emit(renderer.WithBandBackground(band, page.Origin, page.ColumnWidth, elementFragmentHeight, ctx, elementFragment), elementFragmentHeight);
                    emitted = true;
                }

                if (emitted)
                {
                    reached = renderer.EffectiveElementBottom(lone, ctx, matrixPlans);
                    remaining.RemoveAt(0);
                    if (remaining.Count > 0)
                    {
                        sliceTop = remaining[0].Bounds.Y;
                        if (!BandRenderer.CanPaginateTablix(remaining[0]))
                        {
                            BreakOrAdvance(page, def, renderer, ctx);
                        }
                    }
                }
                else
                {
                    BreakOrAdvance(page, def, renderer, ctx); // out of room → fresh column/page, full height
                }
                continue;
            }

            // Render the slice rebased so sliceTop lands at the page's current Y (top of the new page/column).
            var origin = new Point(page.Origin.X, page.CurrentY - sliceTop);
            var fragmentHeight = sliceBottom - sliceTop;
            var fragment = renderer.RenderElements(slice, origin, ctx, matrixPlans);
            page.Emit(renderer.WithBandBackground(band, page.Origin, page.ColumnWidth, fragmentHeight, ctx, fragment), fragmentHeight);
            reached = sliceBottom;

            foreach (var el in slice)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                remaining.Remove(el);
            }
            if (remaining.Count > 0)
            {
                sliceTop = remaining[0].Bounds.Y; // next slice starts at the first un-emitted element's top
                // A paginating matrix continues in the REMAINING space of this column (EmitTablixSliced fills it,
                // then breaks itself), so it doesn't waste the rest of the page; everything else breaks now.
                if (!BandRenderer.CanPaginateTablix(remaining[0]))
                {
                    BreakOrAdvance(page, def, renderer, ctx);
                }
            }
        }

        // Preserve the band's declared height: a band whose declared Height exceeds its content (intentional
        // trailing whitespace), or an empty oversized band, must still consume that height — the same total the
        // non-split path would (Measure = Max(band.Height, content)). Flow the trailing whitespace across pages.
        // A shrink-opt-in band has bandTarget == content, so trailing is zero and this is a no-op.
        var trailing = bandTarget - reached;
        while (trailing > Unit.Zero)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var available = page.RemainingInColumn;
            if (available <= Unit.Zero)
            {
                BreakOrAdvance(page, def, renderer, ctx);
                continue;
            }
            if (trailing <= available)
            {
                page.Emit(renderer.WithBandBackground(band, page.Origin, page.ColumnWidth, trailing, ctx, []), trailing);
                break;
            }
            page.Emit(renderer.WithBandBackground(band, page.Origin, page.ColumnWidth, available, ctx, []), available);
            trailing -= available;
            BreakOrAdvance(page, def, renderer, ctx);
        }
    }

    /// <summary>Paginates a Tablix (matrix OR flat) too big for one page, emitting it one page-tile at a time. A
    /// tall Tablix splits by ROW; a matrix with <see cref="Elements.TablixElement.MinColumnWidth"/> set that is also
    /// too WIDE splits by COLUMN as well — the column tiles of a row-band are emitted first, then the next row-band
    /// (SSRS "Across then Down"), with the headers reprinted on every tile. Always emits ≥1 row (and ≥1 column) per
    /// tile, so it terminates.</summary>
    private void EmitTablixSliced(IBand band, Elements.TablixElement tablix, PageAccumulator page, BandRenderer renderer,
        ReportExpressionContext ctx, ReportDefinition def, MatrixPlans? matrixPlans)
    {
        // Smallest worthwhile slice: the header band + one data row. If less than that is left (and we're not
        // already at the column top, where we must emit anyway to make progress), break to a fresh column first so
        // a slice never overflows by a stray header+row. A matrix's header is its column-group levels; a flat
        // table declares its header block.
        int colLevels = tablix.ColumnGroups.Count(g => !string.IsNullOrWhiteSpace(g.GroupExpression));
        int headerRows = colLevels > 0 ? colLevels : Math.Max(0, tablix.HeaderRowCount);
        if (colLevels > 0 && tablix.GetMeasureCells().Count > 1)
        {
            headerRows++;
        }

        int startRow = 0;
        while (true) // row-bands (down the rows)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            int visibleHeaders = startRow == 0 || tablix.RepeatColumnHeaders ? headerRows : 0;
            var minSlice = Unit.FromMm((visibleHeaders + 1) * Internal.TablixRenderer.RowHeightMm);
            if (page.RemainingInColumn <= Unit.Zero || (!page.AtColumnTop && page.RemainingInColumn < minSlice))
            {
                BreakOrAdvance(page, def, renderer, ctx);
            }
            // One height for the whole row-band so every column tile of the band spans the SAME rows (they must
            // line up). Captured once, here, then reused for each column tile on its fresh page.
            var bandHeight = page.RemainingInColumn;
            int startCol = 0;
            int nextRowOfBand = -1;
            while (true) // column tiles of this row-band (across the columns)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var origin = new Point(page.Origin.X, page.CurrentY - tablix.Bounds.Y);
                var (prims, height, nextRow, nextCol) =
                    renderer.RenderTablixTile(tablix, origin, ctx, startRow, startCol, bandHeight, page.ColumnWidth, matrixPlans);
                page.Emit(renderer.WithBandBackground(band, page.Origin, page.ColumnWidth, height, ctx, prims), height);
                nextRowOfBand = nextRow;
                if (nextCol < 0)
                {
                    break; // every column of this row-band is drawn
                }
                startCol = nextCol;
                BreakOrAdvance(page, def, renderer, ctx); // next column tile on a fresh column/page
            }
            if (nextRowOfBand < 0)
            {
                break; // matrix fully drawn (all rows, all columns)
            }
            startRow = nextRowOfBand;
            BreakOrAdvance(page, def, renderer, ctx); // next row-band on a fresh column/page
        }
    }

    /// <summary>Snake to the next column if one is available, otherwise break to a new page.</summary>
    private void BreakOrAdvance(PageAccumulator page, ReportDefinition def, BandRenderer renderer, ReportExpressionContext ctx)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        // A one-off report header can consume the entire first page. Its remaining columns share
        // the same unusable top, so skip them and try a new physical page before rejecting the layout.
        if (page.FullColumnHeight <= Unit.Zero || !page.AdvanceColumn())
        {
            BreakPage(def, page, renderer, ctx);
        }
        if (page.RemainingInColumn <= Unit.Zero)
        {
            throw new InvalidOperationException(
                "Não há área útil para continuar a banda após a quebra de página. Verifique os cabeçalhos repetidos e o rodapé.");
        }
    }

    private void EnsureRoom(PageAccumulator page, Unit needed, ReportDefinition def,
        BandRenderer renderer, ReportExpressionContext ctx)
    {
        if (page.Fits(needed))
        {
            return;
        }
        // Multi-column (snake): move to the next column on the same physical page before breaking it.
        if (page.AdvanceColumn())
        {
            return;
        }
        BreakPage(def, page, renderer, ctx);
    }

    private void BreakPage(ReportDefinition def, PageAccumulator page, BandRenderer renderer, ReportExpressionContext ctx)
    {
        EmitPageFooter(def, page, renderer, ctx);
        page.Flush();
        ctx.ResetPage();
        ctx.PageNumber = page.PageNumber + _pageNumberOffset;
        SetContentBottom(def, page, ctx);
        EmitPageHeader(def, page, renderer, ctx);
        // Reprint the headers of groups that span this break (RepeatHeaderOnNewPage), below the page header, so a
        // continuation page still shows which group(s) the rows belong to. Outer→inner (registration order).
        for (int depth = 0; depth < def.Groups.Count; depth++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var group = def.Groups[depth];
            if (group.Header is null || !_repeatHeaders.Contains(group))
            {
                continue;
            }
            using var selection = ctx.UseGroup(depth);
            if (!IsBandVisible(group, ctx) || !IsBandVisible(group.Header, ctx)) continue;
            var layout = renderer.Render(group.Header, page.Origin, ctx, width: page.ColumnWidth);
            page.Emit(layout.Primitives, layout.Height);
        }
        page.MarkColumnTop(); // snake columns on the new page begin below its page header
    }

    private void SetContentBottom(ReportDefinition definition, PageAccumulator page, IReportExpressionContext context)
    {
        var setup = definition.PageSetup;
        var footerHeight = definition.PageFooter is { } footer && IsBandVisible(footer, context) ? footer.Height : Unit.Zero;
        page.ContentBottom = setup.IsContinuous ? new Unit(int.MaxValue / 2) : setup.PageHeight - setup.Margins.Bottom - footerHeight;
    }

    private void EmitPageHeader(ReportDefinition def, PageAccumulator page, BandRenderer renderer, IReportExpressionContext ctx)
    {
        if (def.PageHeader is null || !IsBandVisible(def.PageHeader, ctx))
        {
            return;
        }
        // First-page suppression: known up front (page 1 is page 1 on both passes).
        if (page.PageNumber == 1 && !def.PageHeader.PrintOnFirstPage)
        {
            return;
        }
        // Last-page suppression: needs the total page count, which is only known on the second pass
        // (ctx.TotalPages > 0). Suppressing the last page's header never changes the count — the content
        // that fit on the last page WITH the header still fits without it, and nothing flows in after it.
        if (ctx.TotalPages > 0 && page.PageNumber == ctx.TotalPages && !def.PageHeader.PrintOnLastPage)
        {
            return;
        }
        var layout = renderer.Render(def.PageHeader, page.Origin, ctx, width: def.PageSetup.ContentWidth);
        page.Emit(layout.Primitives, layout.Height);
    }

    private void EmitPageFooter(ReportDefinition def, PageAccumulator page, BandRenderer renderer, IReportExpressionContext ctx)
    {
        if (def.PageFooter is null || !IsBandVisible(def.PageFooter, ctx))
        {
            return;
        }
        // First-page / last-page suppression. The footer is bottom-anchored (EmitFixed below does NOT consume
        // content Y), so suppressing it never reflows content — page count is unaffected on either page.
        // Last-page gating needs the total, known only on the second pass (ctx.TotalPages > 0).
        if (page.PageNumber == 1 && !def.PageFooter.PrintOnFirstPage)
        {
            return;
        }
        if (ctx.TotalPages > 0 && page.PageNumber == ctx.TotalPages && !def.PageFooter.PrintOnLastPage)
        {
            return;
        }
        // PageFooter is anchored at the bottom of the page: origin Y = (pageHeight - margin.Bottom - footer.Height).
        if (def.PageSetup.IsContinuous)
        {
            // No bottom anchor for continuous paper — emit inline at current Y.
            var layout = renderer.Render(def.PageFooter, page.Origin, ctx, width: def.PageSetup.ContentWidth);
            page.Emit(layout.Primitives, layout.Height);
            return;
        }
        var footerY = def.PageSetup.PageHeight - def.PageSetup.Margins.Bottom - def.PageFooter.Height;
        var origin = new Point(def.PageSetup.Margins.Left, footerY);
        var fixedLayout = renderer.Render(def.PageFooter, origin, ctx, width: def.PageSetup.ContentWidth);
        page.EmitFixed(fixedLayout.Primitives);
    }

    private void ValidateLayoutExpressions(PaginationRequest request, CancellationToken token)
    {
        var validator = new LayoutExpressionValidator(request.Definition, request.Parameters, _compiler);
        if (validator.Validate(token).FirstOrDefault() is { } error)
        {
            throw new LayoutExpressionValidationException(error);
        }
        if (Reporting.Parameters.ParameterDependencies.Check(request.Definition.Parameters, overrides: request.Parameters) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }
    }

    private void ApplyParameters(ReportExpressionContext ctx, PaginationRequest request)
    {
        foreach (var p in request.Definition.Parameters)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            object? value;
            if (request.Parameters.TryGetValue(p.Name, out var v))
            {
                value = v; // prompted/host-supplied value wins
            }
            else if (p.DefaultValue is not null)
            {
                value = p.DefaultValue; // literal default
            }
            else if (!string.IsNullOrEmpty(p.DefaultValueExpression))
            {
                // Expression default (=Today(), =DateAdd(...), =Parameters!Other.Value). Evaluated here, in
                // declaration order, so a default referencing an earlier parameter sees its seeded value. A
                // failing expression falls back to null rather than aborting the run.
                try { value = _evaluator.Evaluate(p.DefaultValueExpression, ctx); }
                catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException) { value = null; }
            }
            else
            {
                value = null;
            }
            ctx.ParametersStore.Set(p.Name, value);
        }
    }

    [GeneratedRegex(@"\bPage\.(Total|TotalPages)\b", RegexOptions.Compiled)]
    private static partial Regex PageTotalReference();

    /// <summary>True when the page header or footer must be suppressed on the last page
    /// (<c>PrintOnLastPage=false</c>). This requires a second pass to learn the total page count, because the
    /// last page can't be identified during the forward-only first pass.</summary>
    private static bool UsesLastPageGating(ReportDefinition def)
        => def.PageHeader is { PrintOnLastPage: false } || def.PageFooter is { PrintOnLastPage: false };

    /// <summary>Checks whether the definition references <c>Page.Total</c> anywhere — used to
    /// decide whether a second pass is necessary.</summary>
    private static bool UsesTotalPages(ReportDefinition def)
        => DefinitionInspection.Walk(def).OfType<string>().Any(ReferencesPageTotal);

    private static bool ReferencesPageTotal(string text)
        => Regex.IsMatch(text, @"\b(?:Page\.(?:Total|TotalPages)|TotalPages|Globals[!.]TotalPages)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private IEnumerable<Elements.ReportElement> EnumerateAllElements(ReportDefinition def)
    {
        foreach (var e in Enumerate(def.ReportHeader)) yield return e;
        foreach (var e in Enumerate(def.PageHeader)) yield return e;
        foreach (var group in def.Groups)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            foreach (var e in Enumerate(group.Header)) yield return e;
            foreach (var e in Enumerate(group.Footer)) yield return e;
        }
        foreach (var e in def.Detail.Elements) yield return e;
        foreach (var e in Enumerate(def.PageFooter)) yield return e;
        foreach (var e in Enumerate(def.ReportFooter)) yield return e;
    }

    private static IEnumerable<Elements.ReportElement> Enumerate(IBand? band)
        => band is null ? [] : band.Elements;
}
