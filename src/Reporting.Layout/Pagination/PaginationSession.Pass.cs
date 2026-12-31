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
        IAsyncEnumerator<IterationRow>? reader, IAnalysisCollector? analysis = null, SequentialGroupPlan? groupPlan = null)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        var def = request.Definition;
        var (ctx, passRows) = PreparePass(request, rows, allSources, totalPagesHint);
        rows = passRows;
        analysis?.Start(ctx);
        var primarySourceName = def.Detail.DataSetName;
        // Look up the parent's DataSourceDefinition so EmitSubDetails can resolve relations
        // by name (e.g. "PedidosDeCliente" → ChildSource=Pedidos, ChildField=cliente_id).
        var primaryDef = primarySourceName is null
            ? null
            : request.Definition.DataSources.FirstOrDefault(d =>
                string.Equals(d.Name, primarySourceName, StringComparison.Ordinal));

        var bandRenderer = CreateBandRenderer(request, allSources, measurer);
        var storage = reader is not null && _watermarks?.RequiresTotalPages == true ? request.WatermarkStorage : null;
        using var marks = analysis is null && _watermarks is { } resolver &&
            (!resolver.RequiresTotalPages || totalPagesHint > 0 || storage is not null)
            ? new WatermarkPass(def, resolver, ctx, _pageNumberOffset, totalPagesHint, storage, _cancellationToken)
            : null;
        var page = new PageAccumulator(def.PageSetup, _budget, _cancellationToken,
            marks?.SelectSink(_pageSink) ?? _pageSink, _measurementLimit);
        if (marks is not null) page.ResolveSetup = marks.Resolve;

        var flow = new PageFlow(def, page, bandRenderer, ctx, IsBandVisible, _pageNumberOffset, _cancellationToken);
        if (analysis is null) flow.Initialize();

        var emitter = new BandEmitter(page, bandRenderer, ctx, flow, IsBandVisible, _cancellationToken);
        if (analysis is null) emitter.BeginReport(def);

        var groups = new GroupStack(def.Groups, ctx, analysis is null ? emitter : null, _cancellationToken);
        var newKeys = new object?[def.Groups.Count];

        // RDL Detail.PageBreak.Start / StartAndEnd → break BEFORE the first detail iteration.
        // We hold the break until just before the first row so it only fires when there's
        // actually data; on empty data sets we fall through to NoRowsMessage instead.
        var detail = def.Detail;
        var heightBinding = def.PageSetup.Labels is null ? detail.PropertyExpressions.GetValueOrDefault(nameof(DetailBand.Height)) : null;
        bool emittedDetail = false;
        bool detailBreakStartPending = analysis is null && (detail.Visible || detail.PropertyExpressions.ContainsKey(nameof(IBand.Visible))) && detail.PageBreak is PageBreak.Start or PageBreak.StartAndEnd;
        void StartDetailSection()
        {
            flow.StartSection();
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
            iteration.PublishSources(ctx, _cancellationToken);

            // Phase 1: probe the new row's group keys WITHOUT committing it to the accumulator
            // (so any group footer we emit reflects the closing group's totals, not the new row).
            ctx.SetCurrentRowNoSnapshot(row);
            for (int g = 0; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                newKeys[g] = _evaluator.Evaluate(def.Groups[g].GroupExpression, ctx);
            }

            // Phase 2: close changed groups using the previous row, then initialize new scopes.
            groupPlan?.ValidateOrder(newKeys);
            groups.Transition(newKeys, iteration.GroupInstances);
            // Phase 3: commit the new row to accumulators (group/page/report).
            if (reader is null)
            {
                ctx.SetCurrentRow(row);
            }
            else if (groupPlan is not null)
            {
                // Closing a footer temporarily restores the previous row.
                if (groups.OpenCount < def.Groups.Count) ctx.SetCurrentRowNoSnapshot(row);
                ctx.AccumulateGroupFields(groupPlan.Fields);
            }
            iteration.PublishSources(ctx, _cancellationToken, primarySourceName);
            // RDL CalculatedFields: evaluate each expression with the row in scope and
            // inject the result into Fields under the calculated field's name. Earlier
            // calcs are visible to later ones (sequential evaluation).
            if (primaryDef is not null) BindCalculatedFields(ctx, primaryDef);
            groups.Commit(row);

            // Phase 4: open groups that aren't yet open.
            for (int g = groups.OpenCount; g < def.Groups.Count; g++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                // RDL-style PageBreak unifies NewPageBefore + the new enum. Start /
                // StartAndEnd / Between → break before this group instance opens.
                var brk = def.Groups[g].EffectivePageBreak();
                if (analysis is null && brk is PageBreak.Start or PageBreak.StartAndEnd or PageBreak.Between)
                {
                    flow.StartSection();
                }
                if (_ancestorContext is not null && g < _measurementGroupDepth)
                    ctx.CopyGroupState(_ancestorContext, g);
                else
                    EvaluateGroupVariables(ctx, def.Groups[g], g);
                if (analysis is null && !_measuringGroup && def.Groups[g].KeepTogether && !page.AtColumnTop)
                {
                    var height = MeasureWholeGroup(request, rows, rowIndex, g, newKeys, ctx,
                        page.FullColumnHeight, page.ColumnWidth, measurer);
                    flow.EnsureGroupRoom(height);
                }
                if (analysis is null) emitter.OpenGroup(def.Groups[g], g);
                groups.MarkOpen(iteration.GroupInstances?[g] ?? newKeys[g]);
            }
            ctx.GroupKey = def.Groups.Count > 0 ? newKeys[def.Groups.Count - 1] : null;

            _variables!.Evaluate(_evaluator, ctx, variable => variable.Scope == Reporting.Parameters.VariableScope.Row, ctx.VariablesStore.Set, _cancellationToken);

            // Phase 5: emit the detail band. A band taller than a full column can never fit even on a fresh
            // page, so it is split across pages/columns. Breakable text splits only at line boundaries.
            // Visibility affects output only. The current record already belongs to its aggregates.
            if (!IsBandVisible(detail, ctx)) continue;
            if (analysis is not null)
            {
                analysis.Add(ctx, _evaluator, _cancellationToken);
                continue;
            }
            if (detailBreakStartPending) StartDetailSection();
            emittedDetail = true;
            emitter.MainDetailDepth = groups.OpenCount;
            if (def.PageSetup.Labels is { } labels)
            {
                emitter.EmitLabel(detail, labels);
            }
            else
            {
                var occurrence = heightBinding is null ? detail : detail with { Height = DetailHeightExpression.Evaluate(heightBinding, _evaluator, ctx) };
                if (_expressionTest is { TestsDetailHeight: true } heightTest)
                {
                    heightTest.ObserveDetailHeight(occurrence.Height, ctx);
                }
                emitter.EmitFlowBand(occurrence);
            }
            emitter.MainDetailDepth = null;

            // Phase 6: emit every declared sub-detail band — each one runs a nested loop over
            // its own DataMember (relation name or registered source). The parent context
            // stays in scope so {Fields.<Parent>.X} keeps resolving inside the child rows.
            if (detail.SubDetails.Count > 0)
            {
                EmitSubDetails(detail.SubDetails, iteration.SourceRows, primaryDef,
                               allSources, emitter, ctx, def, primarySourceName, row);
                // After sub-details finish, the live "Fields" was overwritten by the last
                // child row — put the parent row back so subsequent groups/footers/aggregates
                // see the parent values (and not a stale child).
                ctx.SetCurrentRowNoSnapshot(row);
                if (primarySourceName is not null) ctx.SetSourceCurrentRow(primarySourceName, row);
            }
        }

        if (analysis is not null)
        {
            groups.CloseAll();
            return [];
        }

        if (rowIndex == 0 && !string.IsNullOrEmpty(detail.NoRowsMessage) && IsBandVisible(detail, ctx))
        {
            emitter.EmitNoRows(def, detail.NoRowsMessage);
        }

        groups.CloseAll();

        emitter.EndReport(def, emittedDetail);
        _completedHeight = page.CurrentY - def.PageSetup.Margins.Top;
        page.Flush(isLastPage: true);

        _completedPages = page.PageNumber - 1;
        return marks?.Replay(_pageSink, _cancellationToken) ?? page.Pages.ToList();
    }

    private (ReportExpressionContext Context, IReadOnlyList<IterationRow> Rows) PreparePass(
        PaginationRequest request,
        IReadOnlyList<IterationRow> rows,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        int totalPagesHint)
    {
        var def = request.Definition;
        // RDL <Report><Language> (carried in Metadata["Language"]) sets the report's culture, driving
        // Format/FormatDateTime/Style.Format. Opt-in: absent or invalid → null → the context's default culture.
        var culture = def.ResolveCulture();
        if (request.Language is { } language) culture = language.ResolveFormat(culture);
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

        // Dataset filters already ran before building relationships. Detail filters stay local.
        rows = ApplyFilterAndSort(rows, def.Detail.FilterExpression, def.Detail.SortExpressions,
                                   ctx, def.Detail.DataSetName);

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
        return (ctx, rows);
    }

    private BandRenderer CreateBandRenderer(PaginationRequest request,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        ITextMeasurer measurer)
    {
        var def = request.Definition;
        // Pre-flatten the named-style BasedOn chains once (independent of row data) so per-element resolution is O(1).
        var namedStyles = _namedStyles ??= def.NamedStyles.Count > 0 ? StyleResolver.FlattenNamedStyles(def.NamedStyles) : null;
        return new BandRenderer(_evaluator, _templates, measurer, allSources,
            ResolveDefaultRegionSource(def, request.PrimaryDataSource, request.DataSources.Names),
            renderSubreport: (sub, subBounds, subCtx) => RenderSubreport(sub, subBounds, subCtx, request, measurer),
            mapTileResolver: request.MapTileResolver, mapShapes: _mapShapes,
            namedStyles: namedStyles, cancellationToken: _cancellationToken,
            masterMatrices: new MasterMatrixScope(def, allSources, _cancellationToken),
            expressionTest: _expressionTest, onDiagnostic: RecordDiagnostic, digitalLink: DigitalLink);
    }
}
