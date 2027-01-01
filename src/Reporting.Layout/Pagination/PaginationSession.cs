using Reporting.Elements;
using System.Text.RegularExpressions;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Rendering;

namespace Reporting.Layout.Pagination;

/// <summary>Owns one pagination run, including its counting pass and final delivery.</summary>
internal sealed partial class PaginationSession
{
    internal Reporting.Barcode.Gs1.Gs1DigitalLink? DigitalLink { get; init; }
    private readonly Reporting.Maps.MapShapeCatalog _mapShapes;
    private readonly ExpressionCompiler _compiler;
    private readonly ExpressionEvaluator _evaluator;
    private readonly TemplateRenderer _templates;
    private IReadOnlyDictionary<string, Styling.Style>? _namedStyles;
    private ExpressionTest? _expressionTest;
    private CancellationToken _cancellationToken;
    private PaginationBudget _budget = new(null);
    private Action<RenderedPage>? _pageSink;
    private int _completedPages;
    private WatermarkResolver? _watermarks;
    private Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> _preparedSources = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReportDefinition?> _resolvedSubreports = new(StringComparer.Ordinal);
    private readonly ExpressionFunctionRegistry? _functions;

    internal PaginationSession(ExpressionCompiler compiler, ExpressionFunctionRegistry? functions,
        Reporting.Maps.MapShapeCatalog mapShapes, Action<RenderedPage>? sink = null, ExpressionTest? test = null)
    {
        _compiler = compiler;
        _mapShapes = mapShapes;
        _functions = functions;
        _pageSink = sink;
        _expressionTest = test;
        _evaluator = new ExpressionEvaluator(compiler);
        _templates = new TemplateRenderer(_evaluator);
    }

    private Func<string, object?[], object?>? ResolveFunctions(PaginationRequest request)
    {
        var messages = request.Messages ?? request.Definition.BindMessages(request.Language);
        _evaluator.Messages = messages;
        Func<string, object?[], object?>? resolver = request.ScriptRun is { } run
            ? (name, arguments) => run.Invoke(name, arguments, messages)
            : request.ReportScriptResolver ?? request.CodeFunctionResolver;
        return (request.Functions ?? _functions)?.CreateResolver(resolver, messages) ?? resolver;
    }

    internal async Task<RenderedReport> ExecuteAsync(PaginationRequest request, CancellationToken ct)
    {
        request = InitializeRequest(request, ct);
        var groupPlan = SequentialGroupPlan.Create(request);
        if (_expressionTest is null && TryGetSequentialSource(request, groupPlan) is { } source)
        {
            using var layout = Reporting.Diagnostics.ReportTelemetry.Start("layout", ct);
            await using var reader = ReadSequentialRows(source, ct).GetAsyncEnumerator(ct);
            var pages = await ExecutePassAsync(request, [], _preparedSources,
                request.Measurer ?? new AverageWidthTextMeasurer(), 0, reader, groupPlan: groupPlan).ConfigureAwait(false);
            var report = new RenderedReport(request.Definition.Name, new(pages))
            {
                Globalization = request.DocumentCulture,
                Diagnostics = WithRenderDiagnostics(InspectLimitations(request.Definition))
            };
            layout.Complete();
            return report;
        }

        var allSources = await MaterializeAsync(request, ct).ConfigureAwait(false);

        ct.ThrowIfCancellationRequested();
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("layout", ct);
        var result = ExecutePrepared(request, allSources, ct);
        operation.Complete();
        return result with { Globalization = request.DocumentCulture };
    }

    private PaginationRequest InitializeRequest(PaginationRequest request, CancellationToken ct)
    {
        _strictBarcodes = request.StrictBarcodes;
        _budget = new PaginationBudget(request.Limits);
        ct.ThrowIfCancellationRequested();
        request = request.ResolveContent();
        ValidatePageSetup(request.Definition);
        ValidateLayoutExpressions(request, ct);
        if (request.SubreportDepth == 0 && (request.Definition.Watermarks is not null || request.Definition.PageSetup.Form?.Expressions is not null))
            _watermarks = new WatermarkResolver(request.Definition, _compiler);
        if (request.Definition.NamedStyles.Count > 0)
        {
            _namedStyles = StyleResolver.FlattenNamedStyles(request.Definition.NamedStyles);
        }
        _cancellationToken = ct;
        // Opt-in: wire the report's Code.X(...) resolver (null unless the host enabled it).
        _evaluator.CodeFunctionResolver = ResolveFunctions(request);
        if (request.Definition.DataSources.Any(source => source.Binding is not null))
        {
            var values = new Dictionary<string, object?>(request.Parameters, StringComparer.OrdinalIgnoreCase);
            var context = new ReportExpressionContext(_evaluator, request.Definition.ResolveCulture())
            {
                CancellationToken = ct
            };
            ApplyParameters(context, request, values);
            request = request.ResolveBindings(values);
        }
        return request;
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
        _strictBarcodes = request.StrictBarcodes && !twoPass;
        var firstPass = ExecutePass(request, iterationRows, allSources, measurer, totalPagesHint: 0);
        int totalPages = _completedPages;
        _pageSink = finalSink;
        // A second pass is needed when an expression references Page.Total/TotalPages (so the count must be
        // known), OR when a page header/footer must be suppressed on the last page (PrintOnLastPage=false) —
        // the last page can't be identified during the forward-only first pass, only its total count can.
        if (!twoPass)
        {
            return new RenderedReport(request.Definition.Name, new EquatableArray<RenderedPage>(firstPass.ToArray()))
            {
                Diagnostics = WithRenderDiagnostics(diagnostics)
            };
        }
        _expressionTest = test;
        _strictBarcodes = request.StrictBarcodes;
        _renderDiagnostics.Clear();
        var secondPass = ExecutePass(request, iterationRows, allSources, measurer, totalPagesHint: totalPages);
        return new RenderedReport(request.Definition.Name, new EquatableArray<RenderedPage>(secondPass.ToArray()))
        {
            Diagnostics = WithRenderDiagnostics(diagnostics)
        };
    }

    private bool IsBandVisible(IBand band, IReportExpressionContext context)
        => band.PropertyExpressions.TryGetValue(nameof(IBand.Visible), out var expression)
            ? _evaluator.Evaluate<bool>(expression, context)
            : band.Visible;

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

    private void ApplyParameters(ReportExpressionContext ctx, PaginationRequest request, Dictionary<string, object?>? values = null)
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
            if (values is not null) values[p.Name] = value;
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
    private bool UsesTotalPages(ReportDefinition def)
        => _watermarks?.RequiresTotalPages == true ||
            DefinitionInspection.Walk(def).OfType<string>().Any(ReferencesPageTotal);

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
