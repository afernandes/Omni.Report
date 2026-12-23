using Reporting.Bands;
using Reporting.Expressions;
using Reporting.Layout.Internal;
using Reporting.Layout.Pagination;

namespace Reporting.Layout;

/// <summary>Default <see cref="IReportPaginator"/> — produces a fully positioned
/// <see cref="RenderedReport"/> from a definition + data.</summary>
/// <remarks>
/// <para>Algorithm: two-pass when the report references <c>Page.Total</c>, single-pass otherwise.</para>
/// <para>Within each pass: iterate primary data source rows, detect group transitions,
/// emit Report header → Page headers → Group headers (open) → Detail (per row) →
/// Group footers (close) → Page footers → Report footer. Page break occurs when the
/// next band wouldn't fit between the page header bottom and the page footer top.</para>
/// <para>Each call creates an isolated session. Concurrent requests share the thread-safe
/// expression compiler and the optional host function registry.</para>
/// </remarks>
public sealed partial class ReportPaginator : IReportPaginator
{
    /// <summary>Host-owned resolver prefix. Never serialized in the report definition.</summary>
    public Reporting.Barcode.Gs1.Gs1DigitalLink? DigitalLink { get; init; }

    /// <summary>Optional isolated shape catalog. An explicit catalog never reads global registrations.</summary>
    public Reporting.Maps.MapShapeCatalog? MapShapes { get; init; }

    private readonly ExpressionCompiler _compiler;
    private readonly ExpressionFunctionRegistry? _functions;

    /// <summary>Creates a paginator.</summary>
    /// <param name="compiler">Expression compiler to reuse. Passing one shares its parse cache across runs,
    /// which is the difference between compiling every expression once and compiling it per row. Null builds
    /// a private compiler, fine for a one-off render.</param>
    public ReportPaginator(ExpressionCompiler? compiler = null)
    {
        _compiler = compiler ?? new ExpressionCompiler();
    }

    /// <summary>Creates a paginator using a host-owned function registry.</summary>
    public ReportPaginator(ExpressionCompiler? compiler, ExpressionFunctionRegistry? functions) : this(compiler)
        => _functions = functions;

    private PaginationSession CreateSession(PaginationRequest request, Action<RenderedPage>? sink = null, ExpressionTest? test = null)
        => new(_compiler, _functions, request.MapShapes ?? MapShapes ?? Reporting.Maps.MapShapeRegistry.Snapshot(), sink, test)
        {
            DigitalLink = request.DigitalLink ?? DigitalLink
        };

    /// <inheritdoc />
    public Task<RenderedReport> PaginateAsync(PaginationRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return CreateSession(request).ExecuteAsync(request, ct);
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

    /// <summary>Captures the actual encoded input and resolved settings of a barcode in the final layout pass.</summary>
    public Task<ExpressionTestResult> TestBarcodeAsync(PaginationRequest request, string elementId,
        int recordIndex = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrEmpty(elementId);
        ArgumentOutOfRangeException.ThrowIfNegative(recordIndex);
        var test = new ExpressionTest(elementId, "true", recordIndex, false, null, false) { TestsBarcode = true };
        return RunExpressionTestAsync(request, test, cancellationToken);
    }

    /// <summary>Evaluates draft rules at one emitted band occurrence using the report expression context.</summary>
    public Task<ExpressionTestResult> TestConditionalFormatsAsync(PaginationRequest request, string elementId,
        IReadOnlyList<Styling.ConditionalFormat> rules, int recordIndex = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentOutOfRangeException.ThrowIfNegative(recordIndex);
        var test = new ExpressionTest(elementId, "true", recordIndex, false, null, false) { Rules = rules.ToArray() };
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
        var run = CreateSession(request, static _ => { }, test);
        await Task.Run(() => run.ExecuteAsync(request, cancellationToken), cancellationToken).ConfigureAwait(false);
        return test.Result();
    }
}
