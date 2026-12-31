using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Optional host authorization and preparation callback for preview detail reports.</summary>
    [Parameter] public Func<Reporting.Layout.ReportDrillthrough, CancellationToken, Task<Reporting.Layout.PreparedReport>>? OpenDetailAsync { get; set; }
    /// <summary>Optional restriction for hyperlinks in the preview.</summary>
    [Parameter] public Func<string, bool>? AllowHyperlink { get; set; }

    [Parameter] public DesignerState? InitialState { get; set; }
    /// <summary>Application functions available to expressions in this configuration.</summary>
    [Parameter] public Reporting.Expressions.ExpressionFunctionRegistry? Functions { get; set; }
    private Reporting.Expressions.ExpressionFunctionRegistry? ActiveFunctions => Functions
        ?? Services.GetService(typeof(Reporting.Expressions.ExpressionFunctionRegistry)) as Reporting.Expressions.ExpressionFunctionRegistry;

    [Parameter] public bool StrictRdlMigration { get; set; }
    [Parameter] public EventCallback<byte[]> OnSaved { get; set; }
    /// <summary>Work budget for interactive previews; hosts can replace it for their workloads.</summary>
    [Parameter]
    public Reporting.Layout.PaginationLimits PreviewLimits { get; set; } = new()
    {
        MaxSourceRows = 100_000,
        MaxIterationRows = 200_000,
        MaxPages = 2_000,
        MaxPrimitives = 1_000_000
    };

    public DesignerState State { get; private set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    // Optional: hosts without logging configured (some tests, minimal MAUI setups) get a no-op logger instead of a
    // resolution failure. Falls on the host's pipeline (Seq, Application Insights, OpenTelemetry) when present.
    private Microsoft.Extensions.Logging.ILogger? _logger;
    private Microsoft.Extensions.Logging.ILogger Logger => _logger ??=
        Services.GetService(typeof(Microsoft.Extensions.Logging.ILogger<ReportDesigner>)) as Microsoft.Extensions.Logging.ILogger
        ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    private Features.Preview.PreviewSession _preview = default!;
    private bool _replaceColorsOpen;
    private bool _aboutOpen;
    private ElementReference _rootRef;

    // ── Parameter prompt cache (per session) ──────────────────────────────────
    /// <summary>Runtime parameter values supplied by the user via <see cref="ParameterPromptDialog"/>.
    /// Cached for the duration of the session so subsequent previews/exports don't re-ask.</summary>
    private Dictionary<string, string?> _paramValues => State.ActiveTab.ParameterValues;
    private DotNetObjectReference<ReportDesigner>? _selfRef;

    protected override void OnInitialized()
    {
        State = InitialState ?? new DesignerState();
        State.RdlAdapter ??= Services.GetService<Reporting.Serialization.IRdlAdapter>();
        _preview = new(State);
        _selection = new(State);
        var files = new Features.Documents.DocumentFiles(State,
            Services.GetService<Features.Documents.IReportStorage>(), DownloadDocumentAsync);
        _documents = new(State, files, FlushCodeAsync, SuspendCodeAsync);
        _documents.ActiveDocumentChanged += OnActiveDocumentChanged;
        State.Changed += OnDesignerChanged;

        _output = CreateOutputSession();
        _resources = new(Services.GetServices<Features.Formatting.IReportResourceProvider>(), () => _preferences, ApplyWorkspaceAsync)
        {
            FontOptions = Services.GetService<Microsoft.Extensions.Options.IOptions<Features.Formatting.DesignerFontOptions>>()?.Value ?? new(),
            Palette = Services.GetService<Reporting.Styling.ReportPalette>(),
            ColorOptions = Services.GetService<Microsoft.Extensions.Options.IOptions<Features.Formatting.Colors.DesignerColorOptions>>()?.Value ?? new(),
            SelectionColors = () => State.SelectedElements.Count == 1 ? State.Report.DesignColors(State.SelectedElements[0]) : null,
            UsedColors = () => Features.Formatting.Colors.ReportColorCollector.Collect(State.Report),
            UsedFonts = () => State.Report.AllElements().Select(e => e.FontFamily)
                .Append(State.Report.PageSetup.Watermark?.Text?.Font.Family ?? string.Empty)
        };
        _commandService = CreateCommandService();
        _commands = _commandService.Commands;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_revealSource is { } source)
        {
            _revealSource = null;
            await Js.InvokeVoidAsync("omniDesigner.revealOutline", _rootRef, source);
        }
        if (firstRender)
        {
            _selfRef ??= DotNetObjectReference.Create(this);
            try
            {
                await Js.InvokeVoidAsync("omniDesigner.register", _rootRef, _selfRef);
                await Js.InvokeVoidAsync("omniDesigner.setTheme", State.Theme, _rootRef);
                await Js.InvokeVoidAsync("omniDesigner.focus", _rootRef);
                await InitializeWorkspaceAsync();
            }
            catch (JSException) { }
            catch (InvalidOperationException) { /* pre-render */ }
            _focusScope.Root = _rootRef;
        }
        else if (_focusRootPending)
        {
            _focusRootPending = false;
            try { await _rootRef.FocusAsync(preventScroll: true); }
            catch (JSDisconnectedException) { }
            catch (JSException) { }
            catch (InvalidOperationException) { }
        }
        await UpdateFitAsync();
        await RevealSheetSelectionAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _documents.ActiveDocumentChanged -= OnActiveDocumentChanged;
        _documents.Dispose();
        _analysis?.Cancel();
        State.Changed -= OnDesignerChanged;
        try { _output.Dispose(); }
        finally { _preview.Dispose(); }
        State.IsPreviewing = false;
        try { await Js.InvokeVoidAsync("omniDesigner.unregister", _rootRef); }
        catch (JSException) { }
        catch (JSDisconnectedException) { }
        catch (InvalidOperationException) { }
        _selfRef?.Dispose();
    }

    private void OnSelectionChanged(ElementViewModel? element) => State.SelectedElement = element;
    private void OnActiveBandChanged(BandViewModel? band) => State.ActiveBand = band;

    private readonly Reporting.Designer.Blazor.Services.DesignerFocusScope _focusScope = new();
    private bool _focusRootPending;

    // Set by designer.js (focusin), not by the render: the key event carries no target, so the JS side reports it.
    private bool _focusInTextField;

    private void OnDesignerChanged()
    {
        _layoutDiagnostics = null;
        if (_problemsOpen) _ = AnalyzeAsync(true);
        StateHasChanged();
    }

    private void OnActiveDocumentChanged()
    {
        _richEditor = null;
        _componentEdit = null;
        _expressionDraft = null;
        _bindingPath = null;
        _issues = [];
        ResetExcel();
        _output.Reset();
        _measureIndex = null;
        _preview.Reset();
        _expressionEditorOpen = false;
        _dsEditorOpen = false;
    }
}
