using Reporting.DataSources;
using Reporting.Layout;

namespace Reporting.CodeFirst;

/// <summary>The output of <see cref="ReportBuilderRoot.Build"/>: a self-contained report ready
/// to paginate. Wraps the <see cref="Definition"/> AST and a <see cref="DataSources"/> registry
/// containing every data source registered via the fluent <c>DataSource</c> calls.</summary>
public sealed class Report
{
    /// <summary>Host-owned resolver prefix. Never serialized in the report definition.</summary>
    public Reporting.Barcode.Gs1.Gs1DigitalLink? DigitalLink { get; init; }

    /// <summary>Optional isolated shape catalog. An explicit catalog never reads global registrations.</summary>
    public Reporting.Maps.MapShapeCatalog? MapShapes { get; init; }

    /// <summary>Creates a report from an already-built <paramref name="definition"/> and its
    /// <paramref name="dataSources"/> registry. Normally produced by <see cref="ReportBuilderRoot.Build"/>;
    /// use this directly only when constructing the definition by hand.</summary>
    public Report(ReportDefinition definition, DataSourceRegistry dataSources)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(dataSources);
        Definition = definition;
        TemplateDefinition = definition;
        DataSources = dataSources;
    }

    /// <summary>The immutable report definition AST (page setup, bands, parameters, data source metadata).</summary>
    public ReportDefinition Definition { get; }

    /// <summary>Original declarations for persistence and switching between company themes.</summary>
    public ReportDefinition TemplateDefinition { get; private init; }

    private Func<ReportDefinition, ReportDefinition>? ThemeProjection { get; init; }

    /// <summary>Creates a themed execution from this template, preserving data sources, maps and functions.</summary>
    public Report WithTheme(Layout.ReportThemeCatalog catalog, string id, string version, Action<string>? onMissing = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Project(TemplateDefinition, source => catalog.Resolve(source, id, version, onMissing));
    }

    /// <summary>Returns a report with the requested style edits and the same runtime registrations.</summary>
    public Report WithStyles(Action<Layout.ReportStyleEditor> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var editor = new Layout.ReportStyleEditor(TemplateDefinition);
        configure(editor);
        return Project(editor.Definition, ThemeProjection);
    }

    /// <summary>Returns an independent execution that retains the original template for persistence.</summary>
    public Report WithLanguage(Globalization.ReportLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return Project(TemplateDefinition, ThemeProjection, language);
    }

    /// <summary>Applies valid JSON translations to a new report, preserving the host and theme configuration.</summary>
    public Report WithTranslations(ReadOnlyMemory<byte> json, Func<Globalization.TranslationDifference, bool>? select = null) =>
        Project(TemplateDefinition.ImportTranslations(json, select), ThemeProjection);

    /// <summary>Applies selected spreadsheet translations without changing the original report.</summary>
    public Report WithTranslations(IEnumerable<Globalization.TranslationRow> rows,
        Func<Globalization.TranslationDifference, bool>? select = null) =>
        Project(TemplateDefinition.ImportTranslations(rows, select), ThemeProjection);

    /// <summary>Current execution settings. Null preserves ordinary report behavior.</summary>
    public Globalization.ReportLanguage? Language { get; private init; }

    /// <summary>Returns a report whose scripts run only through the supplied host policy.</summary>
    public Report WithScripts(Expressions.Scripting.IReportScriptExecutionHost host) =>
        Project(TemplateDefinition, ThemeProjection, scripts: host ?? throw new ArgumentNullException(nameof(host)));

    private Expressions.Scripting.IReportScriptExecutionHost? ScriptHost { get; init; }

    private Report Project(ReportDefinition source, Func<ReportDefinition, ReportDefinition>? projection,
        Globalization.ReportLanguage? language = null, Expressions.Scripting.IReportScriptExecutionHost? scripts = null) =>
        new(projection?.Invoke(source) ?? source, DataSources)
        {
            TemplateDefinition = source,
            ThemeProjection = projection,
            Language = language ?? Language,
            ScriptHost = scripts ?? ScriptHost,
            Functions = Functions,
            DigitalLink = DigitalLink,
            MapShapes = MapShapes
        };

    /// <summary>The registry of live data sources backing the report's <c>Fields.*</c> resolution at render time.</summary>
    public DataSourceRegistry DataSources { get; }

    /// <summary>Application functions available to expressions in this configuration.</summary>
    public Reporting.Expressions.ExpressionFunctionRegistry? Functions { get; init; }

    /// <summary>Streams authorized rows when possible and preserves full evaluation for global operations.</summary>
    public Layout.Tabular.AnalysisSource StreamAnalysis(
        Func<ReportDefinition, Data.AnalysisColumn, bool> authorize,
        IReadOnlyDictionary<string, object?>? parameters = null)
        => new ReportPaginator().StreamAnalysis(new PaginationRequest
        {
            Definition = Definition,
            Language = Language,
            DataSources = DataSources,
            Functions = Functions,
            Parameters = parameters ?? new Dictionary<string, object?>()
        }, authorize);

    /// <summary>Executes the declared analysis projection with a mandatory host policy for every column.</summary>
    public Task<Layout.Tabular.AnalysisTable> ProjectAsync(
        Func<ReportDefinition, Data.AnalysisColumn, bool> authorize,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
        => new ReportPaginator().ProjectAsync(new PaginationRequest
        {
            Definition = Definition,
            Language = Language,
            DataSources = DataSources,
            Functions = Functions,
            Parameters = parameters ?? new Dictionary<string, object?>()
        }, authorize, cancellationToken);

    /// <summary>Paginates the report with the given parameters (optional).</summary>
    public async Task<RenderedReport> PaginateAsync(
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        using var run = ScriptHost?.Open(Definition, cancellationToken);
        return await new ReportPaginator().PaginateAsync(CreateRequest(parameters, run), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Prepares a fresh document for interactive viewing, retaining the language and host registrations.</summary>
    public async Task<PreparedReport> PrepareAsync(IReadOnlyDictionary<string, object?>? parameters = null,
        PreparedReportOptions? options = null, CancellationToken cancellationToken = default)
    {
        using var run = ScriptHost?.Open(Definition, cancellationToken);
        return await new ReportPaginator().PrepareAsync(CreateRequest(parameters, run), options, cancellationToken)
            .ConfigureAwait(false);
    }

    private PaginationRequest CreateRequest(IReadOnlyDictionary<string, object?>? parameters,
        Expressions.Scripting.IReportScriptRun? run) => new()
        {
            ScriptRun = run,
            Definition = Definition,
            Language = Language,
            Functions = Functions,
            DigitalLink = DigitalLink,
            MapShapes = MapShapes,
            DataSources = DataSources,
            Parameters = parameters ?? new Dictionary<string, object?>(),
        };
}
