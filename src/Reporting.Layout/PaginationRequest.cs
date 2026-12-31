using Reporting.DataSources;
using Reporting.Rendering;

namespace Reporting.Layout;

/// <summary>Inputs required to paginate a <c>ReportDefinition</c>.</summary>
public sealed class PaginationRequest
{
    /// <summary>Host-owned resolver prefix. Never serialized in the report definition.</summary>
    public Reporting.Barcode.Gs1.Gs1DigitalLink? DigitalLink { get; init; }

    /// <summary>Reject barcode failures before releasing any page. Streaming then buffers the report.</summary>
    public bool StrictBarcodes { get; init; }

    /// <summary>Optional isolated shape catalog. An explicit catalog never reads global registrations.</summary>
    public Reporting.Maps.MapShapeCatalog? MapShapes { get; init; }

    /// <summary>Host guarantee that the detail source is sorted ascending by these group fields,
    /// outermost first (null first, ordinal strings). An empty list makes no guarantee.
    /// An order violation during streaming aborts the execution.</summary>
    public IReadOnlyList<string> OrderedGroupFields { get; init; } = [];

    /// <summary>Opt into compressed temporary pages for sequential reports where only the watermark
    /// requires Page.Total. Null keeps the normal in-memory counting pass.</summary>
    public PreparedReportOptions? WatermarkStorage { get; init; }

    /// <summary>Optional budgets for provider reads and layout work across the entire execution.</summary>
    public PaginationLimits? Limits { get; init; }

    /// <summary>The report to render. Required.</summary>
    public required ReportDefinition Definition { get => _definition; init => _definition = value; }
    private ReportDefinition _definition = null!;

    /// <summary>Content language and optional formatting override for this execution only.</summary>
    public Globalization.ReportLanguage? Language { get; init; }

    /// <summary>Optional host-authorized execution. The caller owns and disposes the run.</summary>
    public Expressions.Scripting.IReportScriptRun? ScriptRun { get; init; }

    internal Globalization.ReportMessages? Messages { get; set; }

    internal DocumentGlobalization DocumentCulture =>
        DocumentGlobalization.FromMessages(Messages!, Definition.ResolveCulture());

    internal PaginationRequest ResolveContent()
    {
        var copy = (PaginationRequest)MemberwiseClone();
        copy.Messages = Definition.BindMessages(Language);
        if (Language is not null) copy._definition = ReportContent.Localize(Definition, copy.Messages);
        return copy;
    }

    private DataSourceRegistry _sources = null!;
    private IReadOnlyDictionary<string, object?> _parameters = new Dictionary<string, object?>();

    internal PaginationRequest ResolveBindings(IReadOnlyDictionary<string, object?> values)
    {
        var copy = (PaginationRequest)MemberwiseClone();
        // Use the same evaluated defaults for provider arguments, filters and layout passes.
        copy._parameters = values;
        copy._sources = DataSources.Resolve(Definition.DataSources, values);
        return copy;
    }

    /// <summary>Named data sources available to bound bands and data regions.</summary>
    public required DataSourceRegistry DataSources { get => _sources; init => _sources = value; }

    /// <summary>Parameter values supplied by the caller. Missing parameters fall back to
    /// <c>ReportParameter.DefaultValue</c>.</summary>
    public IReadOnlyDictionary<string, object?> Parameters { get => _parameters; init => _parameters = value; }

    /// <summary>Text measurer used for CanGrow / wrap calculation. Defaults to
    /// <see cref="AverageWidthTextMeasurer"/>.</summary>
    public ITextMeasurer? Measurer { get; init; }

    /// <summary>Default dataset for data regions without an explicit binding in an unbound detail report.
    /// Only the detail band's own dataset controls its repetition.</summary>
    public string? PrimaryDataSource { get; init; }

    /// <summary>Application functions take precedence over the optional embedded-code resolver.</summary>
    public Reporting.Expressions.ExpressionFunctionRegistry? Functions { get; init; }

    /// <summary>Optional resolver for RDL <c>Code.MethodName(...)</c> calls (the report's Code
    /// block). <c>null</c> by default — the core never executes C#. Supply one from the opt-in
    /// <c>Reporting.Expressions.Roslyn</c> package (<c>RoslynCode.CreateResolver(...)</c>) to
    /// enable custom code. Carries the security implications of running embedded C#.</summary>
    public Func<string, object?[], object?>? CodeFunctionResolver { get; init; }

    /// <summary>Resolver authorized for this definition only. Subreports do not inherit it.</summary>
    public Func<string, object?[], object?>? ReportScriptResolver { get; init; }

    /// <summary>Optional resolver for <see cref="Reporting.Elements.SubreportElement"/> elements
    /// that reference a child report by id (<c>ReportId</c>). Returns the child definition, or
    /// <c>null</c> to skip rendering it. Inline subreports (<c>InlineDefinition</c>) render without
    /// a resolver. The child paginates against this request's data sources at the subreport's width.</summary>
    public Func<string, ReportDefinition?>? SubreportResolver { get; init; }

    /// <summary>Optional resolver for a <see cref="Reporting.Elements.MapElement"/> raster basemap.
    /// The engine computes the visible Web-Mercator tile grid and calls this once per tile; the host
    /// returns the encoded image bytes (PNG/JPEG) or <c>null</c> to skip that tile. Left null, maps
    /// render vector-only (shapes + graticule + markers). Network fetching lives in the host/an opt-in
    /// package — the core engine stays offline and deterministic.</summary>
    public Func<MapTileRequest, byte[]?>? MapTileResolver { get; init; }

    /// <summary>Nesting depth for subreports — incremented for each embedded child. Guards against a
    /// report that references itself. Public callers always start at the default (0).</summary>
    internal int SubreportDepth { get; init; }
}
