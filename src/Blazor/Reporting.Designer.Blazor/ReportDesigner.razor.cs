using Reporting.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Output;
using Reporting.Printing;
namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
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

    private readonly Services.DesignerMenuCoordinator _menus = new();
    private IReadOnlyList<byte[]> _previewPages = [];
    private int _previewCurrentPage;
    private Reporting.Layout.PreparedReport? _previewPrepared;
    private int _previewZoom = 100;
    // window.devicePixelRatio, read when a preview is prepared (the window may have moved to another screen since).
    private double _devicePixelRatio = 1;
    private bool _pageSetupOpen;
    private bool _expressionEditorOpen;
    private bool _printDialogOpen;
    private bool _aboutOpen;
    private ElementReference _rootRef;

    // ── Parameter prompt cache (per session) ──────────────────────────────────
    /// <summary>Runtime parameter values supplied by the user via <see cref="ParameterPromptDialog"/>.
    /// Cached for the duration of the session so subsequent previews/exports don't re-ask.</summary>
    private Dictionary<string, string?> _paramValues => State.ActiveTab.ParameterValues;
    private bool _paramPromptOpen;
    private TaskCompletionSource<IReadOnlyDictionary<string, string?>?>? _paramPromptTcs;
    private DotNetObjectReference<ReportDesigner>? _selfRef;

    // Context menu state — populated by OnContextMenuRequest JS interop.
    private bool _ctxVisible;
    private double _ctxX;
    private double _ctxY;
    private IReadOnlyList<ContextMenu.ContextMenuItem> _ctxItems = Array.Empty<ContextMenu.ContextMenuItem>();

    // Data source editor dialog state.
    private bool _dsEditorOpen;
    private DesignerDataSource? _dsEditing;

    // Group binding dialog state.
    private bool _groupEditorOpen;
    private BandViewModel? _groupEditing;

    /// <summary>RDL band properties dialog state — opened from the band's right-click menu
    /// or via "report.bandprops" in the command palette.</summary>
    private bool _bandPropsOpen;
    private BandViewModel? _bandPropsEditing;

    protected override void OnInitialized()
    {
        State = InitialState ?? new DesignerState();
        State.Changed += OnDesignerChanged;
        _visibleTab = State.ActiveTab;
        _visibleReport = State.Report;

        // Resolve the exporter registry from DI — when the host registered exporters,
        // we'll get one descriptor per format. When nothing's registered, descriptors
        // is empty and the preview toolbar simply hides the export buttons. Optional
        // service: if no registry was registered we degrade silently to "no exports".
        if (Services.GetService(typeof(Reporting.Designer.Blazor.Services.IExporterRegistry))
            is Reporting.Designer.Blazor.Services.IExporterRegistry registry)
        {
            _exporterDescriptors = registry.Descriptors;
        }
        _commands = Reporting.Designer.Blazor.Services.DesignerCommandCatalog.Build(_exporterDescriptors, key => T(key));
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _selfRef ??= DotNetObjectReference.Create(this);
            try
            {
                await Js.InvokeVoidAsync("omniDesigner.register", _rootRef, _selfRef);
                await Js.InvokeVoidAsync("omniDesigner.setTheme", State.Theme, _rootRef);
                await Js.InvokeVoidAsync("omniDesigner.focus", _rootRef);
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
    }

    public async ValueTask DisposeAsync()
    {
        _childRequest?.Cancel();
        State.Changed -= OnDesignerChanged;
        _previewCancellation?.Cancel();
        _previewPages = [];
        _previewPrepared?.Dispose();
        _previewPrepared = null;
        _paramPromptTcs?.TrySetResult(null);
        try { await Js.InvokeVoidAsync("omniDesigner.unregister", _rootRef); }
        catch (JSException) { }
        catch (JSDisconnectedException) { }
        catch (InvalidOperationException) { }
        _selfRef?.Dispose();
    }

    private void ToggleSelectedProperty(bool locked)
    {
        var commands = new List<IDesignerCommand>();
        foreach (var element in State.SelectedElements.ToArray())
        {
            var before = element.ToElement();
            var beforeLocked = element.IsLocked;
            if (locked) { element.IsLocked = !element.IsLocked; }
            else { element.IsVisible = !element.IsVisible; }
            commands.Add(new ElementSnapshotCommand(element, before, element.ToElement(), beforeLocked, element.IsLocked));
        }
        if (commands.Count > 0)
        {
            State.History.RecordExecuted(new CompositeCommand(locked ? "Lock selection" : "Change visibility", commands));
        }
    }

    private int TotalElementCount => State.Report.Bands.Sum(b => b.Elements.Count);

    /// <summary>Counts how many elements have validation errors in their expression.
    /// Computed each render — costs O(elements × tokens) which is negligible in practice.</summary>
    private int TotalExpressionErrors => ExpressionProblems().Count();

    /// <summary>Real paper + orientation label for the status bar (e.g. "A4 · Retrato"). The design
    /// canvas isn't paginated, so there is no honest page-count to show here — paper size is.</summary>
    private string PaperLabel
    {
        get
        {
            var ps = State.Report.PageSetup;
            var orient = ps.Orientation == Reporting.Paper.Orientation.Landscape ? "Landscape" : "Portrait";
            return $"{ps.Paper.Name} · {T(orient)}";
        }
    }

    /// <summary>Real connection kind of the first data source — shown instead of a blanket
    /// "conectado" (the designer doesn't verify live connections). Empty when there is no source.</summary>
    private string DataSourceKindLabel => State.DataSources.FirstOrDefault()?.Kind switch
    {
        DataConnectionKind.InMemory => T("in-memory"),
        DataConnectionKind.Sqlite => "SQLite",
        DataConnectionKind.PostgreSql => "PostgreSQL",
        DataConnectionKind.SqlServer => "SQL Server",
        DataConnectionKind.MySql => "MySQL",
        _ => string.Empty,
    };

    /// <summary>Real product version read from the assembly's informational version (build
    /// metadata after '+' stripped) — never a hardcoded string, so the About box can't drift.</summary>
    private static string AppVersion
    {
        get
        {
            var asm = typeof(ReportDesigner).Assembly;
            var attr = (System.Reflection.AssemblyInformationalVersionAttribute?)
                System.Attribute.GetCustomAttribute(asm, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            var info = attr?.InformationalVersion;
            if (!string.IsNullOrEmpty(info))
            {
                var plus = info.IndexOf('+');
                return plus >= 0 ? info[..plus] : info;
            }
            return asm.GetName().Version?.ToString() ?? "—";
        }
    }

    /// <summary>The live .NET runtime description, e.g. ".NET 10.0.0".</summary>
    private static string RuntimeLabel => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

    private string CurrentBandLabel
    {
        get
        {
            if (State.SelectedElement is null)
            {
                return T("Detail");
            }
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(State.SelectedElement));
            return band is null ? T("Detail") : GetBandLabel(band);
        }
    }

    // ─── Selection / mutation ───────────────────────────────────────────────────
    private void OnSelectionChanged(ElementViewModel? element) => State.SelectedElement = element;
    private void OnActiveBandChanged(BandViewModel? band) => State.ActiveBand = band;

    // ─── Context menu builders ──────────────────────────────────────────────────
    /// <summary>Opens the right-click menu for an element (or multi-selection).</summary>
    public void OpenElementContextMenu(ElementViewModel element, double clientX, double clientY)
    {
        // Promote the right-clicked element into the selection if it isn't already part of
        // it — matches every OS file manager: right-click selects the target first.
        if (!State.SelectedElements.Contains(element))
        {
            State.SelectedElement = element;
        }
        var multi = State.SelectedElements.Count > 1;
        _ctxItems = new[]
        {
            new ContextMenu.ContextMenuItem { Label = T("Edit component"), Shortcut = "F2", IsDisabled = multi || element.IsLocked, OnClick = EventCallback.Factory.Create(this, EditSelectionAsync) },
            new ContextMenu.ContextMenuItem { Label = multi ? T("Cut ({0})", State.SelectedElements.Count) : T("Cut"), Shortcut = "Ctrl+X", OnClick = EventCallback.Factory.Create(this, OnCut) },
            new ContextMenu.ContextMenuItem { Label = multi ? T("Copy ({0})", State.SelectedElements.Count) : T("Copy"),   Shortcut = "Ctrl+C", OnClick = EventCallback.Factory.Create(this, OnCopy) },
            new ContextMenu.ContextMenuItem { Label = T("Duplicate"), Shortcut = "Ctrl+D", OnClick = EventCallback.Factory.Create(this, DuplicateSelected) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = T("Bring to front"),  OnClick = EventCallback.Factory.Create(this, BringToFront) },
            new ContextMenu.ContextMenuItem { Label = T("Bring forward"),  OnClick = EventCallback.Factory.Create(this, () => ChangeZOrder(+1)) },
            new ContextMenu.ContextMenuItem { Label = T("Send backward"),   OnClick = EventCallback.Factory.Create(this, () => ChangeZOrder(-1)) },
            new ContextMenu.ContextMenuItem { Label = T("Send to back"),    OnClick = EventCallback.Factory.Create(this, SendToBack) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = T("Center in band (horizontal)"), OnClick = EventCallback.Factory.Create(this, CenterInBandH) },
            new ContextMenu.ContextMenuItem { Label = T("Center in band (vertical)"), OnClick = EventCallback.Factory.Create(this, CenterInBandV) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = T("Align left"),  IsDisabled = !multi, OnClick = EventCallback.Factory.Create(this, () => Align(AlignOp.Left)) },
            new ContextMenu.ContextMenuItem { Label = T("Center horizontally"),     IsDisabled = !multi, OnClick = EventCallback.Factory.Create(this, () => Align(AlignOp.CenterH)) },
            new ContextMenu.ContextMenuItem { Label = T("Align right"),   IsDisabled = !multi, OnClick = EventCallback.Factory.Create(this, () => Align(AlignOp.Right)) },
            new ContextMenu.ContextMenuItem { Label = T("Match width"),       IsDisabled = !multi, OnClick = EventCallback.Factory.Create(this, () => Align(AlignOp.SameWidth)) },
            new ContextMenu.ContextMenuItem { Label = T("Match height"),        IsDisabled = !multi, OnClick = EventCallback.Factory.Create(this, () => Align(AlignOp.SameHeight)) },
            new ContextMenu.ContextMenuItem { Label = T("Match size"),       IsDisabled = !multi, OnClick = EventCallback.Factory.Create(this, () => Align(AlignOp.SameBoth)) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = element.IsLocked ? T("Unlock") : T("Lock"), OnClick = EventCallback.Factory.Create(this, () => ToggleSelectedProperty(true)) },
            new ContextMenu.ContextMenuItem { Label = element.IsVisible ? T("Hide") : T("Show"),     OnClick = EventCallback.Factory.Create(this, () => ToggleSelectedProperty(false)) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = T("Delete"), Shortcut = "Del", IsDanger = true, OnClick = EventCallback.Factory.Create(this, OnDeleteSelected) },
        };
        ShowContextMenu(clientX, clientY);
    }

    /// <summary>Opens the right-click menu for a band (strip or empty band area).</summary>
    public void OpenBandContextMenu(BandViewModel band, double clientX, double clientY)
    {
        State.ActiveBand = band;
        var isGroup = band.Kind is DesignerBandKind.GroupHeader or DesignerBandKind.GroupFooter;
        var items = new List<ContextMenu.ContextMenuItem>
        {
            new() { Label = T("Insert label here"),    OnClick = EventCallback.Factory.Create(this, () => OnInsert(DesignerElementKind.Label)) },
            new() { Label = T("Insert text box here"),  OnClick = EventCallback.Factory.Create(this, () => OnInsert(DesignerElementKind.TextBox)) },
            new() { Label = T("Paste here"), Shortcut = "Ctrl+V", IsDisabled = State.Clipboard.Count == 0, OnClick = EventCallback.Factory.Create(this, OnPaste) },
            ContextMenu.ContextMenuItem.Separator(),
            new() { Label = T("Select all in band"), Shortcut = "Ctrl+A", IsDisabled = band.Elements.Count == 0, OnClick = EventCallback.Factory.Create(this, () => State.SelectMany(band.Elements)) },
        };
        if (isGroup)
        {
            items.Add(ContextMenu.ContextMenuItem.Separator());
            var label = string.IsNullOrEmpty(band.GroupExpression)
                ? "Group by… (choose field)"
                : $"Edit grouping ({band.GroupExpression})";
            items.Add(new() { Label = label, OnClick = EventCallback.Factory.Create(this, () => OpenGroupBinding(band)) });
        }
        // RDL band properties — every band kind shows the entry (the dialog hides/shows
        // sections per kind). Detail/SubDetail show NoRowsMessage + Filter/Sort + PageBreak;
        // Group shows Filter/Sort + Variables + PageBreak; others show PageBreak only.
        items.Add(ContextMenu.ContextMenuItem.Separator());
        items.Add(new() { Label = T("Band properties…"), OnClick = EventCallback.Factory.Create(this, () => OpenBandProperties(band)) });
        items.Add(new() { Label = T("Page setup…"), OnClick = EventCallback.Factory.Create(this, OnOpenPageSetup) });
        _ctxItems = items.ToArray();
        ShowContextMenu(clientX, clientY);
    }

    private void OpenGroupBinding(BandViewModel band)
    {
        _groupEditing = band;
        _groupEditorOpen = true;
    }

    /// <summary>Opens the RDL band properties dialog (PageBreak / NoRowsMessage / Filter /
    /// Sort / Variables — whichever apply to this band kind).</summary>
    private void OpenBandProperties(BandViewModel band)
    {
        _bandPropsEditing = band;
        _bandPropsOpen = true;
    }

    /// <summary>Opens the right-click menu for the page background (outside any element/band).</summary>
    public void OpenPageContextMenu(double clientX, double clientY)
    {
        _ctxItems = new[]
        {
            new ContextMenu.ContextMenuItem { Label = T("Paste"), Shortcut = "Ctrl+V", IsDisabled = State.Clipboard.Count == 0, OnClick = EventCallback.Factory.Create(this, OnPaste) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = State.GridVisible ? T("Hide grid") : T("Show grid"), OnClick = EventCallback.Factory.Create(this, () => State.GridVisible = !State.GridVisible) },
            new ContextMenu.ContextMenuItem { Label = State.SnapToGrid  ? T("Disable snapping") : T("Enable snapping"), OnClick = EventCallback.Factory.Create(this, () => State.SnapToGrid = !State.SnapToGrid) },
            ContextMenu.ContextMenuItem.Separator(),
            new ContextMenu.ContextMenuItem { Label = T("Page setup…"), OnClick = EventCallback.Factory.Create(this, OnOpenPageSetup) },
            new ContextMenu.ContextMenuItem { Label = T("Preview"), Shortcut = "F5",  OnClick = EventCallback.Factory.Create(this, async () => await OnPreview()) },
        };
        ShowContextMenu(clientX, clientY);
    }

    private void ShowContextMenu(double clientX, double clientY)
    {
        _ctxX = clientX;
        _ctxY = clientY;
        _ctxVisible = true;
        // [JSInvokable] doesn't auto-trigger render in Blazor — fields would just sit there
        // until something else mutated state. Force the render so the menu shows on the
        // first right-click instead of waiting for an unrelated state change.
        StateHasChanged();
    }

    private void CloseContextMenu()
    {
        _ctxVisible = false;
        StateHasChanged();
    }

    // JSInvokable bridge so .el / .band / .page can fire @oncontextmenu (which doesn't
    // include the element identity) and the JS side can re-route to the right C# method
    // with the necessary id payload.
    [JSInvokable]
    public Task OnContextMenuRequest(string target, string? id, double x, double y)
    {
        switch (target)
        {
            case "element":
                if (id is not null)
                {
                    var el = State.Report.Bands.SelectMany(b => b.Elements).FirstOrDefault(e => e.Id == id);
                    if (el is not null)
                    {
                        OpenElementContextMenu(el, x, y);
                    }
                }
                break;
            case "band":
                var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == id);
                if (band is not null)
                {
                    OpenBandContextMenu(band, x, y);
                }
                break;
            case "page":
                OpenPageContextMenu(x, y);
                break;
        }
        return Task.CompletedTask;
    }

    private void OnInsert(DesignerElementKind kind) =>
        InsertElement(NewElement(kind, Unit.FromMm(15), Unit.FromMm(2)));

    private void OnInsertComponent(ReportComponentRegistration component) =>
        InsertElement(NewComponent(component, Unit.FromMm(15), Unit.FromMm(2)));

    private static ElementViewModel NewComponent(ReportComponentRegistration registration, Unit x, Unit y)
    {
        var element = ElementViewModel.FromElement(registration.Create());
        element.X = x;
        element.Y = y;
        return element;
    }

    private void InsertElement(ElementViewModel element)
    {
        // Honour the active band — click-toolbox / Insert-menu adds to whichever band the
        // user last clicked on. Falls back to Detail (or the first band) if nothing's
        // focused yet, matching the historical default behaviour.
        var band = State.ActiveBand
                ?? State.Report.FindBand(DesignerBandKind.Detail)
                ?? State.Report.Bands.First();
        FitElementInBand(band, element);
        State.History.Push(new AddElementCommand(band, element));
        State.SelectedElement = element;
    }

    /// <summary>Mutates element X/Y and band Height (if needed) so the element fits inside
    /// the band's bounds. Used on Paste, Toolbox click, Toolbox drop, and Field drop. The
    /// rule: never shrink the element — grow the band instead. Losing user content is the
    /// worse failure.</summary>
    private void FitElementInBand(BandViewModel band, ElementViewModel element)
    {
        if (BandDesignArea.For(State.Report.PageSetup, band) is { } area)
        {
            element.Bounds = area.Fit(element.Bounds);
            return;
        }
        var bandHmm = band.Height.ToMm();
        var elHmm = element.Height.ToMm();
        var elYmm = element.Y.ToMm();
        if (elYmm < 0) { elYmm = 0; element.Y = Unit.Zero; }
        if (elYmm + elHmm <= bandHmm)
        {
            return;        // already fits — nothing to do
        }
        if (elHmm <= bandHmm)
        {
            // Slide the element up so it fits within the band's current height.
            element.Y = Unit.FromMm(bandHmm - elHmm);
        }
        else
        {
            // Element is taller than the band itself — grow the band to accommodate.
            element.Y = Unit.Zero;
            band.Height = Unit.FromMm(elHmm);
        }
    }

    private ElementViewModel NewElement(DesignerElementKind kind, Unit x, Unit y)
    {
        // Per-kind creation defaults (size, placeholder text/expression) live on the [ToolboxElement]
        // annotation — see ToolboxCatalog. A new element only needs that one annotation, not edits here.
        var spec = ToolboxCatalog.For(kind);
        var element = new ElementViewModel(kind, Guid.NewGuid().ToString("n"))
        {
            X = x,
            Y = y,
            Width = Unit.FromMm(spec.DefaultWidthMm),
            Height = Unit.FromMm(spec.DefaultHeightMm),
            Text = spec.DefaultText ?? string.Empty,
            Expression = spec.DefaultExpression ?? string.Empty,
        };
        return element;
    }

    private void OnDeleteSelected()
    {
        // Snapshot first — removing from band.Elements mutates State.SelectedElements (each
        // removal triggers Set → ClearSelection paths). Iterate the snapshot to delete all.
        var targets = State.SelectedElements.ToArray();
        if (targets.Length == 0)
        {
            return;
        }
        State.ClearSelection();
        foreach (var element in targets)
        {
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(element));
            if (band is null)
            {
                continue;
            }
            State.History.Push(new RemoveElementCommand(band, element));
        }
    }

    private async Task OnUndo()
    {
        if (await FlushCodeAsync())
        {
            State.History.Undo();
        }
    }
    private async Task OnRedo()
    {
        if (await FlushCodeAsync())
        {
            State.History.Redo();
        }
    }

    private void OnOpenPageSetup() => _pageSetupOpen = true;
    private void OnPageSetupApplied(Reporting.Paper.PageSetup ps)
    {
        State.Report.PageSetup = ps;
        _pageSetupOpen = false;
    }

    private LeftPanel? _leftPanel;
    private ParameterEditorDialog _parameterEditor = default!;

    private void OnAddVariable()
    {
        var name = $"Var{State.Variables.Count + 1}";
        State.Variables.Add(new DesignerVariable(name));
    }

    private void OnRemoveVariable(DesignerVariable v) => State.Variables.Remove(v);

    /// <summary>Inserts a TextBox pre-bound to a system expression (page number, today,
    /// report name, etc.). Triggered by the new "System" section in the toolbox. Goes
    /// into the active band — typically PageHeader / PageFooter for page numbers.</summary>
    private void OnAddSystemField(ElementToolbox.SystemFieldDescriptor sf)
    {
        var band = State.ActiveBand
                ?? State.Report.FindBand(DesignerBandKind.PageFooter)
                ?? State.Report.FindBand(DesignerBandKind.Detail)
                ?? State.Report.Bands.First();
        var el = NewElement(DesignerElementKind.TextBox, Unit.FromMm(15), Unit.FromMm(2));
        el.Width = Unit.FromMm(Math.Max(20, sf.WidthMm));
        el.Expression = sf.Expression;
        el.Name = SanitizeName(sf.Label);
        FitElementInBand(band, el);
        State.History.Push(new AddElementCommand(band, el));
        State.SelectedElement = el;
        State.ActiveBand = band;
    }

    private static string SanitizeName(string label)
    {
        var sb = new System.Text.StringBuilder(label.Length);
        foreach (var c in label)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
        }
        return sb.Length > 0 ? sb.ToString() : "Field";
    }

    private void OnAddDataSource()
    {
        // Create a blank source with one starter field, then immediately open the editor so
        // the user can rename / add fields / paste JSON. Avoids the previous "ghost source
        // with Id/Name/Value the user can't tell apart" UX.
        var name = $"DataSource{State.DataSources.Count + 1}";
        var ds = new DesignerDataSource(name, new[] { new DesignerField("Campo1", DesignerFieldType.Text) });
        State.DataSources.Add(ds);
        OnEditDataSource(ds);
    }

    private void OnEditDataSource(DesignerDataSource ds)
    {
        _dsEditing = ds;
        _dsEditorOpen = true;
    }

    private void OnDataSourceApplied(DesignerDataSource ds)
    {
        // Source was mutated in-place by the dialog (Name / Fields). All bindings that
        // observe the catalog (DataSourcesTree, ExpressionEditor autocomplete, status bar)
        // re-render via the Notifying.Changed event raised on field assignment.
        StateHasChanged();
    }

    private void OnDataSourceDeleted(DesignerDataSource ds)
    {
        State.DataSources.Remove(ds);
        StateHasChanged();
    }

    // When set, the expression editor edits a per-property binding (PropertyExpressions[path]) instead of
    // the element's primary Text/Expression — this is what the metadata grid's "fx" buttons target.
    private BandViewModel? _bindingBand;
    private string? _bindingPath;
    private int? _measureIndex;

    private async Task OpenInlineExpression(string draft)
    {
        await OpenExpressionEditor();
        _expressionDraft = draft;
    }

    private async Task OpenExpressionEditor(string? bindingPath = null)
    {
        _expressionDraft = null;
        _expressionOwner = null;
        _measureIndex = null;
        _bindingBand = null;
        _bindingPath = bindingPath;
        await LoadReportFunctionsAsync();
        _expressionEditorOpen = true;
    }

    private async Task OpenBandExpression(string path)
    {
        await OpenExpressionEditor(path);
        _bindingBand = _bandPropsEditing;
    }

    private string CurrentEditedExpression()
    {
        if (_bindingBand is not null && _bindingPath is not null)
            return _bindingBand.PropertyExpressions.GetValueOrDefault(_bindingPath) ?? string.Empty;
        if ((_componentEdit?.Draft ?? State.SelectedElement) is not { } el)
        {
            return string.Empty;
        }
        if (_measureIndex is int index) return ((TextBoxElement)el.MatrixMeasures[index].Content!).Expression;
        if (_bindingPath is null && el.Kind == DesignerElementKind.Label) return el.Text;
        return _bindingPath is not null
            ? el.GetPropertyExpression(_bindingPath) ?? string.Empty
            : el.Expression;
    }

    private void OnExpressionApplied(string expression)
    {
        _expressionDraft = null;
        _expressionOwner = null;
        if (_bindingBand is { } band && _bindingPath is { } bandPath)
        {
            State.History.Push(new ChangePropertyCommand<string?>("Edit band expression",
                () => band.PropertyExpressions.GetValueOrDefault(bandPath),
                value => band.SetExpression(bandPath, value), expression));
        }
        else if (_componentEdit is { } session)
        {
            var draft = session.Draft;
            if (_measureIndex is int measure) draft.SetMatrixMeasure(measure, expression: expression);
            else if (_bindingPath is { } binding) draft.SetPropertyExpression(binding, expression);
            else draft.Expression = expression;
        }
        else if (State.SelectedElement is { } el)
        {
            var path = _bindingPath;
            if (_measureIndex is int index)
            {
                State.History.Push(new ChangePropertyCommand<string>("Edit measure expression",
                    () => ((TextBoxElement)el.MatrixMeasures[index].Content!).Expression,
                    value => el.SetMatrixMeasure(index, expression: value), expression));
            }
            else if (path is not null)
            {
                State.History.Push(new ChangePropertyCommand<string?>("Edit expression", () => el.GetPropertyExpression(path), value => el.SetPropertyExpression(path, value), expression));
            }
            else if (el.Kind == DesignerElementKind.Label)
            {
                State.History.Push(new ChangePropertyCommand<string>("Edit text", () => el.Text, value => el.Text = value, expression));
            }
            else
            {
                State.History.Push(new ChangePropertyCommand<string>("Edit expression", () => el.Expression, value => el.Expression = value, expression));
            }
        }
        _bindingBand = null;
        _bindingPath = null;
        _measureIndex = null;
        _expressionEditorOpen = false;
    }

    private void Align(AlignOp op)
    {
        var sel = State.SelectedElements.ToList();
        if (sel.Count < 2)
        {
            return;
        }
        // Build the moves/resizes as commands (each captures the element's CURRENT position as "old"
        // before anything is applied), then push ONE composite so the whole operation is a single
        // undoable Ctrl+Z — matching every other designer mutation. Without this, align/distribute/
        // same-size silently bypassed history and could not be undone.
        var commands = new List<IDesignerCommand>();
        void Move(ElementViewModel e, Unit x, Unit y)
        {
            if (BandDesignArea.For(State.Report, e) is { } area)
            {
                x = area.FitX(x, e.Width);
                y = area.FitY(y, e.Height);
            }
            if (e.X != x || e.Y != y)
            {
                commands.Add(new MoveElementCommand(e, x, y));
            }
        }
        void Resize(ElementViewModel e, Unit w, Unit h)
        {
            if (BandDesignArea.For(State.Report, e) is { } area)
            {
                w = area.FitWidth(e.X, w);
                h = area.FitHeight(e.Y, h);
            }
            if (e.Width != w || e.Height != h)
            {
                commands.Add(new ResizeElementCommand(e, w, h));
            }
        }

        switch (op)
        {
            case AlignOp.Left:
                {
                    var x = sel.Min(e => e.X);
                    foreach (var e in sel)
                    {
                        Move(e, x, e.Y);
                    }
                    break;
                }
            case AlignOp.Right:
                {
                    var right = sel.Max(e => e.X + e.Width);
                    foreach (var e in sel)
                    {
                        Move(e, right - e.Width, e.Y);
                    }
                    break;
                }
            case AlignOp.CenterH:
                {
                    var centerMm = sel.Average(e => (e.X + e.Width / 2).ToMm());
                    foreach (var e in sel)
                    {
                        Move(e, Unit.FromMm(centerMm) - e.Width / 2, e.Y);
                    }
                    break;
                }
            case AlignOp.Top:
                {
                    var y = sel.Min(e => e.Y);
                    foreach (var e in sel)
                    {
                        Move(e, e.X, y);
                    }
                    break;
                }
            case AlignOp.Bottom:
                {
                    var bottom = sel.Max(e => e.Y + e.Height);
                    foreach (var e in sel)
                    {
                        Move(e, e.X, bottom - e.Height);
                    }
                    break;
                }
            case AlignOp.MiddleV:
                {
                    var middleMm = sel.Average(e => (e.Y + e.Height / 2).ToMm());
                    foreach (var e in sel)
                    {
                        Move(e, e.X, Unit.FromMm(middleMm) - e.Height / 2);
                    }
                    break;
                }
            case AlignOp.DistributeH when sel.Count >= 3:
                {
                    var ordered = sel.OrderBy(e => e.X.ToMm()).ToList();
                    var first = ordered.First();
                    var last = ordered.Last();
                    var totalSpan = last.X + last.Width - first.X;
                    var totalWidth = ordered.Sum(e => e.Width.ToMm());
                    var gap = (totalSpan.ToMm() - totalWidth) / (ordered.Count - 1);
                    var cursor = first.X;
                    foreach (var e in ordered)
                    {
                        Move(e, cursor, e.Y);
                        cursor += e.Width + Unit.FromMm(gap);
                    }
                    break;
                }
            case AlignOp.DistributeV when sel.Count >= 3:
                {
                    var ordered = sel.OrderBy(e => e.Y.ToMm()).ToList();
                    var first = ordered.First();
                    var last = ordered.Last();
                    var totalSpan = last.Y + last.Height - first.Y;
                    var totalHeight = ordered.Sum(e => e.Height.ToMm());
                    var gap = (totalSpan.ToMm() - totalHeight) / (ordered.Count - 1);
                    var cursor = first.Y;
                    foreach (var e in ordered)
                    {
                        Move(e, e.X, cursor);
                        cursor += e.Height + Unit.FromMm(gap);
                    }
                    break;
                }
            // Same-size operations use the FIRST element of the selection as the
            // reference (matches Visual Studio + DevExpress). User can pick which one
            // by toggling its selection last (Shift+click reorders SelectedElements).
            case AlignOp.SameWidth:
                {
                    var w = sel[0].Width;
                    foreach (var e in sel)
                    {
                        Resize(e, w, e.Height);
                    }
                    break;
                }
            case AlignOp.SameHeight:
                {
                    var h = sel[0].Height;
                    foreach (var e in sel)
                    {
                        Resize(e, e.Width, h);
                    }
                    break;
                }
            case AlignOp.SameBoth:
                {
                    var w = sel[0].Width;
                    var h = sel[0].Height;
                    foreach (var e in sel)
                    {
                        Resize(e, w, h);
                    }
                    break;
                }
        }

        if (commands.Count > 0)
        {
            State.History.Push(new CompositeCommand($"Align {op}", commands));
        }
    }

    private void ChangeZOrder(int direction)
    {
        foreach (var el in State.SelectedElements.ToArray())
        {
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(el));
            if (band is null)
            {
                continue;
            }
            var idx = band.Elements.IndexOf(el);
            var newIdx = Math.Clamp(idx + direction, 0, band.Elements.Count - 1);
            if (newIdx == idx)
            {
                continue;
            }
            State.History.Push(new ChangePropertyCommand<int>("Change order", () => band.Elements.IndexOf(el), value => band.Elements.Move(band.Elements.IndexOf(el), value), newIdx));
        }
    }

    /// <summary>Sends every selected element to the very end (top) of its band's Z order.</summary>
    private void BringToFront()
    {
        foreach (var el in State.SelectedElements.ToArray())
        {
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(el));
            if (band is null)
            {
                continue;
            }
            var idx = band.Elements.IndexOf(el);
            if (idx == band.Elements.Count - 1)
            {
                continue;
            }
            State.History.Push(new ChangePropertyCommand<int>("Change order", () => band.Elements.IndexOf(el), value => band.Elements.Move(band.Elements.IndexOf(el), value), band.Elements.Count - 1));
        }
    }

    /// <summary>Sends every selected element to the very start (bottom) of its band's Z order.</summary>
    private void SendToBack()
    {
        foreach (var el in State.SelectedElements.ToArray())
        {
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(el));
            if (band is null)
            {
                continue;
            }
            var idx = band.Elements.IndexOf(el);
            if (idx == 0)
            {
                continue;
            }
            State.History.Push(new ChangePropertyCommand<int>("Change order", () => band.Elements.IndexOf(el), value => band.Elements.Move(band.Elements.IndexOf(el), value), 0));
        }
    }

    /// <summary>Centers each selected element horizontally inside its band. Industry-standard
    /// "Center in Container" command — Visual Studio / WinForms calls it Center Horizontally.</summary>
    private void CenterInBandH()
    {
        var pageWidthMm = State.Report.PageSetup.ContentWidth.ToMm();
        foreach (var el in State.SelectedElements.ToArray())
        {
            var elWMm = el.Width.ToMm();
            el.X = Unit.FromMm(Math.Max(0, ((BandDesignArea.For(State.Report, el)?.Width.ToMm() ?? pageWidthMm) - elWMm) / 2));
        }
    }

    /// <summary>Centers each selected element vertically inside its band.</summary>
    private void CenterInBandV()
    {
        foreach (var el in State.SelectedElements.ToArray())
        {
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(el));
            if (band is null)
            {
                continue;
            }
            var bandHmm = (BandDesignArea.For(State.Report, el)?.Height ?? band.Height).ToMm();
            var elHmm = el.Height.ToMm();
            el.Y = Unit.FromMm(Math.Max(0, (bandHmm - elHmm) / 2));
        }
    }

    /// <summary>Duplicates every selected element in-place, offset by (2mm, 2mm). Bound to
    /// Ctrl+D. The duplicates become the new selection so the user can drag them away.</summary>
    private void DuplicateSelected()
    {
        var sources = State.SelectedElements.ToArray();
        if (sources.Length == 0)
        {
            return;
        }
        var copies = new List<ElementViewModel>(sources.Length);
        foreach (var src in sources)
        {
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(src));
            if (band is null)
            {
                continue;
            }
            var copy = src.Clone();
            copy.X = copy.X + Unit.FromMm(2);
            copy.Y = copy.Y + Unit.FromMm(2);
            FitElementInBand(band, copy);
            State.History.Push(new AddElementCommand(band, copy));
            copies.Add(copy);
        }
        if (copies.Count > 0)
        {
            State.SelectMany(copies);
        }
    }

    private void OnCopy()
    {
        if (State.SelectedElements.Count == 0)
        {
            return;
        }
        State.Clipboard = State.SelectedElements.Select(e => e.Clone()).ToList();
    }

    private void OnCut()
    {
        if (State.SelectedElements.Count == 0)
        {
            return;
        }
        State.Clipboard = State.SelectedElements.Select(e => e.Clone()).ToList();
        OnDeleteSelected(); // deletes the whole multi-selection
    }

    private void OnPaste()
    {
        if (State.Clipboard.Count == 0)
        {
            return;
        }        // Resolution order: explicit ActiveBand → band of selected element → Detail → first.
        // ActiveBand is set whenever the user clicks a band-strip or empty band area, so the
        // user can cut/copy from one band and explicitly paste into another.
        var band = State.ActiveBand
                ?? (State.SelectedElement is null
                        ? null
                        : State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(State.SelectedElement!)))
                ?? State.Report.FindBand(DesignerBandKind.Detail)
                ?? State.Report.Bands.First();
        // Paste every clipboard element, each nudged by the same (2,2) offset so a multi-element group keeps its
        // relative layout, then select the pasted set.
        var pastedSet = new List<ElementViewModel>(State.Clipboard.Count);
        foreach (var source in State.Clipboard)
        {
            var pasted = source.Clone();
            pasted.X = pasted.X + Unit.FromMm(2);
            pasted.Y = pasted.Y + Unit.FromMm(2);
            FitElementInBand(band, pasted);
            State.History.Push(new AddElementCommand(band, pasted));
            pastedSet.Add(pasted);
        }
        if (pastedSet.Count == 1)
        {
            State.SelectedElement = pastedSet[0];
        }
        else if (pastedSet.Count > 1)
        {
            State.SelectMany(pastedSet);
        }
    }
    private async Task OnToggleTheme()
    {
        State.ToggleTheme();
        try { await Js.InvokeVoidAsync("omniDesigner.setTheme", State.Theme, _rootRef); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }
    private RightPanel? _rightPanel;
    private bool _propertiesOnly;

    private void OnOpenPalette()
    {
        _propertiesOnly = false;
        State.CommandPaletteOpen = true;
    }

    private void OnSearchProperties()
    {
        _propertiesOnly = true;
        State.CommandPaletteOpen = true;
    }

    private Task<IReadOnlyList<Services.DesignerCommand>> LoadPropertyCommandsAsync() =>
        _rightPanel is not null && !ShowCode && !State.IsPreviewing
            ? _rightPanel.GetPropertyCommandsAsync()
            : Task.FromResult<IReadOnlyList<Services.DesignerCommand>>([]);

    // ─── Tab management ─────────────────────────────────────────────────────────
    private async Task<bool> LeaveDocumentAsync()
    {
        if (!await FlushCodeAsync()) return false;
        if (_codeEditor is { } editor && editor.Tab == State.ActiveTab) await editor.SuspendAsync();
        return true;
    }

    private async Task OnActivateTab(DocumentTab tab)
    {
        if (tab != State.ActiveTab && await LeaveDocumentAsync()) State.ActiveTab = tab;
    }

    private async Task OnCloseTab(DocumentTab tab)
    {
        if (tab != State.ActiveTab || await LeaveDocumentAsync()) State.CloseTab(tab);
    }

    private async Task OnNewTab()
    {
        if (await LeaveDocumentAsync()) State.OpenNewDocument("New");
    }

    // ─── File ───────────────────────────────────────────────────────────────────
    private async Task OnSave()
    {
        if (!await FlushCodeAsync()) return;
        var asJson = string.Equals(Path.GetExtension(State.ActiveTab.FileName), ".repjson", StringComparison.OrdinalIgnoreCase);
        var bytes = State.Save(asJson);
        var fileName = State.ActiveTab.FileName;
        try { await Js.InvokeVoidAsync("omniViewer.download", fileName, asJson ? "application/json" : "application/xml", bytes); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
        if (OnSaved.HasDelegate)
        {
            await OnSaved.InvokeAsync(bytes);
        }
    }

    private async Task OnLoadFile(InputFileChangeEventArgs e)
    {
        if (e.File is null)
        {
            return;
        }
        using var ms = new MemoryStream();
        await using var src = e.File.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024);
        await src.CopyToAsync(ms);
        try
        {
            if (string.Equals(Path.GetExtension(e.File.Name), ".repjson", StringComparison.OrdinalIgnoreCase))
                State.LoadRepJson(ms.ToArray());
            else
                State.Load(ms.ToArray());
            State.ActiveTab.FileName = e.File.Name;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _alert = new("Could not open the file", T("Could not open {0}: {1}", e.File.Name, ex.Message));
            Reporting.Designer.Blazor.Services.DesignerLog.RepxLoadFailed(Logger, ex);
        }
    }

    private async Task OnLoadRdlFile(InputFileChangeEventArgs e)
    {
        if (e.File is null)
        {
            return;
        }
        using var ms = new MemoryStream();
        await using var src = e.File.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024);
        await src.CopyToAsync(ms);
        try
        {
            var warnings = State.LoadRdl(ms.ToArray(), StrictRdlMigration);
            State.ActiveTab.FileName = e.File.Name;
            if (warnings is not null) _alert = new("RDL import warnings", warnings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _alert = new("RDL import failed", T("Could not import {0}: {1}", e.File.Name, ex.Message));
            Reporting.Designer.Blazor.Services.DesignerLog.RdlImportFailed(Logger, ex);
        }
    }

    // RDL export is a DEFINITION serialization (the native model projected to RDL), not a render export — so it
    // goes straight through the RDL serializer, not the IExporterRegistry (which renders to PDF/XLSX/…).
    private async Task OnExportRdl()
    {
        byte[] bytes;
        try
        {
            bytes = State.SaveRdl(StrictRdlMigration, out var warnings);
            if (warnings.Count > 0) _alert = new("RDL export warnings", string.Join(" | ", warnings));
        }
        catch (Reporting.Serialization.RdlMigrationException ex)
        {
            _alert = new("RDL export failed", ex.Message);
            return;
        }
        var fileName = (State.Report.Name ?? "report") + ".rdl";
        try { await Js.InvokeVoidAsync("omniViewer.download", fileName, "application/xml", bytes); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }

    // ─── Preview ────────────────────────────────────────────────────────────────
    // Preview button, F5 and the Preview command. Ignored while an export runs: preparing again would replace the
    // document the export is reading.
    private async Task OnPreview()
    {
        if (_exportingFormat is null && await FlushCodeAsync())
        {
            await PreviewAsync();
        }
    }

    /// <summary>Paginates the current report for preview. If any report parameter has no cached value and the
    /// user hasn't explicitly skipped prompting, opens the <see cref="ParameterPromptDialog"/>
    /// first; otherwise paginates immediately with the cached values. Returns <see langword="true"/> only when THIS
    /// request prepared the current report — a cancelled prompt, a failure or a tab switch leave whatever preview
    /// existed before, which an export must not mistake for the current document.</summary>
    private async Task<bool> PreviewAsync()
    {
        var requestedTab = State.ActiveTab;
        try
        {
            if (Reporting.Parameters.ParameterDependencies.Check(State.Parameters.Select(p => p.ToReportParameter()), T) is { } error)
            {
                _alert = new("Preview failed", error);
                return false;
            }
            foreach (var source in State.DataSources)
            {
                foreach (var binding in source.SqlParameters)
                {
                    if (!string.IsNullOrWhiteSpace(binding.ReportParameter)
                        && !State.Parameters.Any(p => p.Name == binding.ReportParameter))
                    {
                        _alert = new("Preview failed", T("SQL binding {0} in {1} references missing parameter {2}.",
                            binding.SqlName, source.Name, binding.ReportParameter));
                        return false;
                    }
                }
            }

            IReadOnlyDictionary<string, string?>? prompted = null;
            if (State.Parameters.Count > 0 && NeedsParameterPrompt())
            {
                var values = await PromptForParametersAsync();
                if (values is null || !ReferenceEquals(requestedTab, State.ActiveTab))
                {
                    return false; // user cancelled
                }
                _layoutDiagnostics = null;
                prompted = values;
            }

            if (await PaginateAndRenderAsync(prompted) && ReferenceEquals(requestedTab, State.ActiveTab))
            {
                State.IsPreviewing = true;
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            // A broken expression, data source or host service must reach the author, not just the server's stderr.
            // PaginateAndRenderAsync turns the Designer's own cancellation into `false`; a cancellation that still
            // arrives here came from elsewhere — a data source's timeout — and is a failure like any other.
            var failure = Reporting.Expressions.Scripting.ReportScriptExecutionException.Find(ex);
            _alert = new("Preview failed", ex is Reporting.Expressions.LayoutExpressionValidationException layout
                ? layout.Diagnostic.Format(key => T(key))
                : failure is null ? ex.Message : $"{T(failure.Message)} {failure.Diagnostic}".TrimEnd());
            Reporting.Designer.Blazor.Services.DesignerLog.PreviewFailed(Logger, ex);
            return false;
        }
    }

    private bool NeedsParameterPrompt()
    {
        foreach (var p in State.Parameters)
        {
            // Hidden params are driven by default/query and never prompted, so they don't trigger the
            // dialog (a report whose only params are Hidden must not open an empty, never-closing prompt).
            if (p.Hidden)
            {
                continue;
            }
            if (!_paramValues.ContainsKey(p.Name))
            {
                return true;
            }
        }
        return false;
    }

    private Task<IReadOnlyDictionary<string, string?>?> PromptForParametersAsync()
    {
        _paramPromptTcs = new TaskCompletionSource<IReadOnlyDictionary<string, string?>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _paramPromptOpen = true;
        StateHasChanged();
        return _paramPromptTcs.Task;
    }

    private void OnParameterPromptConfirmed((IReadOnlyDictionary<string, string?> Values, bool Remember) result)
    {
        _paramPromptOpen = false;
        _layoutDiagnostics = null;
        _paramValues.Clear();
        if (result.Remember)
        {
            foreach (var kv in result.Values)
            {
                _paramValues[kv.Key] = kv.Value;
            }
        }
        _paramPromptTcs?.TrySetResult(result.Values);
    }

    private void OnParameterPromptCancelled()
    {
        _paramPromptOpen = false;
        _paramPromptTcs?.TrySetResult(null);
    }

    /// <summary>Resolves a parameter's available-values domain for the preview prompt — query-driven and
    /// SSRS-style cascading (the values entered so far filter a dependent parameter). Returns the static list
    /// when the parameter isn't query-driven; an empty list when nothing is configured.</summary>
    private async Task<IReadOnlyList<Reporting.Parameters.ParameterValue>> ResolveParameterOptionsAsync(
        DesignerParameter parameter, IReadOnlyDictionary<string, string?> enteredValues)
    {
        var available = parameter.ToReportParameter().AvailableValues;
        if (available is null)
        {
            return Array.Empty<Reporting.Parameters.ParameterValue>();
        }
        var registry = BuildRuntimeRegistry(enteredValues);
        var context = CoerceParameterValues(enteredValues);
        return await Reporting.DataSources.ParameterValueResolver.ResolveAsync(available, registry, context);
    }

    /// <summary>Builds the report definition, materializes runtime data sources (DB-backed
    /// via <see cref="IDesignerDataConnect"/> when available), runs the paginator, and
    /// rasterizes each page for the preview viewport.</summary>
    private async Task<bool> PaginateAndRenderAsync(IReadOnlyDictionary<string, string?>? prompted = null)
    {
        var previewTab = State.ActiveTab;
        var reportName = State.Report.Name;
        var generation = _previewGeneration;
        _previewCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _previewCancellation = cancellation;
        try
        {
            // Registered before this await so disposal or a newer preview cancels it while the lookup is pending.
            try { _devicePixelRatio = await Js.InvokeAsync<double>("omniDesigner.devicePixelRatio", cancellation.Token); }
            catch (JSException) { }
            catch (InvalidOperationException) { /* pre-render: keep the last known ratio */ }
            cancellation.Token.ThrowIfCancellationRequested();

            var definition = State.BuildDefinition();
            var paginator = new Reporting.Layout.ReportPaginator();

            // Build the runtime registry from the designer's data sources + relations. The
            // factory expands {secret:NAME} placeholders in connection strings, resolves SQL
            // parameter bindings against the prompt cache, and wraps master-detail relations
            // as MasterDetailDataSource views.
            var registry = BuildRuntimeRegistry(prompted);

            // Convert parameter cache to the paginator's runtime dictionary, coercing strings
            // to the declared CLR type (DateTime, decimal, bool).
            var runtimeParams = CoerceParameterValues(prompted);
            var children = await ResolvePreviewChildrenAsync(cancellation.Token);

            using var scripts = OpenScriptRun(definition, cancellation.Token);
            var rendered = await paginator.PrepareAsync(new Reporting.Layout.PaginationRequest
            {
                Definition = definition,
                Functions = ActiveFunctions,
                ReportScriptResolver = ScriptResolver(definition, scripts),
                Limits = PreviewLimits,
                DataSources = registry,
                Parameters = runtimeParams,
                SubreportResolver = children,
            }, cancellationToken: cancellation.Token);

            if (!ReferenceEquals(previewTab, State.ActiveTab) || generation != _previewGeneration) { rendered.Dispose(); return false; }
            _previewPrepared?.Dispose();
            _previewPrepared = rendered;
            _previewReportName = reportName;
            _previewDiagnostics = rendered.Diagnostics.Select(d => d.Message).Distinct().ToArray();
            var pages = new Services.PreviewPageCache(rendered);
            pages.SetScale(_devicePixelRatio * _previewZoom / 100.0);
            _previewPages = pages;
            _previewCurrentPage = 0;
            return true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return false; }
        finally
        {
            if (ReferenceEquals(_previewCancellation, cancellation))
            {
                _previewCancellation = null;
            }
        }
    }

    /// <summary>Builds the runtime <c>DataSourceRegistry</c> for the preview/export paginator:
    /// DB sources materialized via <see cref="IDesignerDataConnect"/>, then any host-supplied
    /// in-memory <see cref="DesignerState.PreviewDataRegistry"/> merged in (so charts/map/tablix
    /// render in the preview without a live database). DB sources of the same name win.</summary>
    private Reporting.DataSources.DataSourceRegistry BuildRuntimeRegistry(IReadOnlyDictionary<string, string?>? prompted = null)
    {
        var registry = BuildDbBackedRegistry(prompted);
        if (State.PreviewDataRegistry is { } preview)
        {
            foreach (var name in preview.Names)
            {
                if (!registry.TryGet(name, out _) && preview.TryGet(name, out var ds))
                {
                    registry.Register(ds);
                }
            }
        }
        return registry;
    }

    /// <summary>Live DB sources only, materialized via <see cref="IDesignerDataConnect"/> when
    /// registered; in-memory ones are skipped (supplied through the preview registry instead).</summary>
    private Reporting.DataSources.DataSourceRegistry BuildDbBackedRegistry(IReadOnlyDictionary<string, string?>? prompted)
    {
        // Look up the factory components from DI without taking a hard dependency.
        var dataConnectAssembly = Services.GetService(typeof(IDesignerDataConnect));
        if (dataConnectAssembly is null)
        {
            // No live-DB service registered — return an empty registry. Reports built
            // against InMemory sources still render: the host registers the runtime data
            // source themselves before calling OnSaved/OnExportXxx.
            return new Reporting.DataSources.DataSourceRegistry();
        }

        // Reflectively call DesignerDataSourceFactory.BuildRegistry — keeps the Designer
        // package free of a hard reference to DataConnect (which pulls all DB drivers).
        var factoryType = Type.GetType("Reporting.Designer.Blazor.DataConnect.DesignerDataSourceFactory, Reporting.Designer.Blazor.DataConnect", throwOnError: false);
        var secretResolver = Services.GetService(typeof(ISecretResolver));
        if (factoryType is not null)
        {
            var method = factoryType.GetMethod("BuildRegistry");
            if (method is not null)
            {
                var runtimeParams = (IReadOnlyDictionary<string, object?>)CoerceParameterValues(prompted);
                var result = method.Invoke(null, new object?[]
                {
                    State.DataSources,
                    State.Relations,
                    runtimeParams,
                    secretResolver,
                });
                if (result is Reporting.DataSources.DataSourceRegistry reg)
                {
                    return reg;
                }
            }
        }
        return new Reporting.DataSources.DataSourceRegistry();
    }

    /// <summary>Converts the prompt cache (all strings) into a runtime dictionary, coercing
    /// each value to the declared CLR type. Expression defaults are left to the paginator.</summary>
    private Dictionary<string, object?> CoerceParameterValues(IReadOnlyDictionary<string, string?>? prompted = null)
    {
        var input = prompted ?? _paramValues;
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var p in State.Parameters)
        {
            var raw = input.TryGetValue(p.Name, out var entered) ? entered : p.DefaultValue;
            if (string.IsNullOrWhiteSpace(raw) && !string.IsNullOrEmpty(p.DefaultValueExpression)) continue;
            dict[p.Name] = p.ParseInput(raw);
        }
        return dict;
    }

    private void ClosePreview()
    {
        _previewPages = [];
        _previewPrepared?.Dispose();
        _previewPrepared = null;
        _previewReportName = null;
        _previewCurrentPage = 0;
        State.IsPreviewing = false;
    }

    // Name of the report _previewPrepared was paginated from — the export's file name, whatever tab is active then.
    private string? _previewReportName;

    /// <summary>Single generic export handler — receives the descriptor the user clicked
    /// and routes to <c>IReportExporter.Export</c>. No hardcoded format list: registering
    /// a new exporter in DI automatically gets a working button + working handler.</summary>
    // Format being exported right now (null = idle). While set, the preview's export and print buttons stay disabled:
    // a click during an export used to be dropped without any sign.
    private string? _exportingFormat;
    // Last preview/export failure, shown to the author until dismissed — it used to reach only the server's stderr.
    private Reporting.Designer.Blazor.Services.DesignerAlert? _alert;

    private void DismissAlert() => _alert = null;

    // The preview toolbar's export: the document on screen is the one prepared, so it is exported as is.
    private async Task OnExport(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        if (_previewPrepared is null || descriptor is null || !TryBeginExport(descriptor))
        {
            return;
        }
        try
        {
            await ExportPreparedAsync(descriptor);
        }
        finally
        {
            EndExport();
        }
    }

    // Menu and palette exports start from the canvas, so the report is prepared first. The busy state is taken
    // BEFORE preparing — a second request cannot start a competing preview — and only a document this request
    // prepared is exported: a failed or cancelled preparation must not export the previous preview.
    private async Task ExportFromMenuAsync(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        if (!TryBeginExport(descriptor))
        {
            return;
        }
        try
        {
            if (await PreviewAsync())
            {
                await ExportPreparedAsync(descriptor);
            }
        }
        finally
        {
            EndExport();
        }
    }

    private bool TryBeginExport(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        if (_exportingFormat is not null)
        {
            return false;
        }
        _exportingFormat = descriptor.Format;
        _alert = null;
        StateHasChanged();
        return true;
    }

    private void EndExport()
    {
        _exportingFormat = null;
        StateHasChanged();
    }

    private async Task ExportPreparedAsync(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        var document = _previewPrepared ?? throw new InvalidOperationException("The preview is unavailable.");
        // Named after the prepared document, fixed before the exporter runs: the author can switch tabs meanwhile,
        // and one report's bytes must not be saved under another report's name.
        var fileName = SafeFileName(_previewReportName ?? string.Empty) + descriptor.FileExtension;
        try
        {
            // The current browser download helper takes the encoded file as a byte array.
            using var ms = new MemoryStream();
            await descriptor.Exporter.ExportAsync(document, ms);
            await TriggerDownload(fileName, descriptor.ContentType, ms.ToArray());
        }
        catch (Exception ex)
        {
            // An exporter is host-pluggable code: whatever it throws becomes a message the author can act on, rather
            // than an unhandled exception that would tear down the circuit. The Designer passes no cancellation
            // token, so a cancellation here (an exporter's own timeout) is a failure too.
            _alert = new("Export failed", T("Could not export to {0}: {1}", descriptor.Label, ex.Message));
            Reporting.Designer.Blazor.Services.DesignerLog.ExportFailed(Logger, descriptor.Format, ex);
        }
    }

    /// <summary>Snapshot of registered exporters at component init time. The list comes
    /// from <see cref="Reporting.Designer.Blazor.Services.IExporterRegistry"/>; resolving
    /// once at OnInitialized keeps the toolbar layout stable across renders.</summary>
    private IReadOnlyList<Reporting.Designer.Blazor.Services.ExporterDescriptor> _exporterDescriptors
        = Array.Empty<Reporting.Designer.Blazor.Services.ExporterDescriptor>();

    /// <summary>Opens the print configuration dialog. The actual printing happens in
    /// <see cref="OnPrintConfirmed"/> after the user clicks Imprimir there. We require a
    /// fresh paginate first — without it the preview pages list is empty and there's
    /// nothing to print.</summary>
    private async Task OnPrint()
    {
        if (_previewPrepared is null)
        {
            // Auto-trigger a preview so the user can come straight from the canvas
            // without having to hit Preview first. Matches Crystal/SSRS Viewer UX where
            // "Print" implicitly runs the report.
            if (!await PaginateAndRenderAsync() || _previewPrepared is null)
            {
                return; // pagination failed
            }
        }
        _printDialogOpen = true;
    }

    /// <summary>Fires when the PrintDialog raises OnPrint. Resolves the print service
    /// from DI (falling back to <see cref="Reporting.Designer.Blazor.Services.BrowserPrintService"/> when no override was
    /// registered) and hands off the request. The dialog handles its own close on
    /// success — we only surface the error path here.</summary>
    private async Task OnPrintConfirmed(Reporting.Designer.Blazor.Services.PrintRequest request)
    {
        if (_previewPrepared is null)
        {
            return;
        }
        // Resolve the print service. DI override (NativePrinterAdapter on MAUI) takes
        // precedence; otherwise we instantiate the universal BrowserPrintService here
        // so hosts that didn't register anything still get working "print via browser"
        // behavior. Zero-config success path.
        var service = Services.GetService(typeof(Reporting.Designer.Blazor.Services.IDesignerPrintService))
                      as Reporting.Designer.Blazor.Services.IDesignerPrintService
                   ?? new Reporting.Designer.Blazor.Services.BrowserPrintService(Js);

        try
        {
            await service.PrintPreparedAsync(_previewPrepared, request);
        }
        catch (Exception ex)
        {
            // Errors surface in the dialog (it catches and shows the message). Log
            // server-side so support can correlate.
            Reporting.Designer.Blazor.Services.DesignerLog.PrintFailed(Logger, ex);
            throw;
        }
    }

    private async Task TriggerDownload(string fileName, string mimeType, byte[] bytes)
    {
        try { await Js.InvokeVoidAsync("omniViewer.download", fileName, mimeType, bytes); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }

    private static string SafeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "report";
        }
        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }

    // ─── Keyboard ───────────────────────────────────────────────────────────────
    private async Task OnKeyDown(KeyboardEventArgs e)
    {
        if (State.CommandPaletteOpen || _focusScope.HasOpenModal)
        {
            return; // the palette and the dialogs handle their own keys; nothing may change the report behind them
        }
        // Designer-wide shortcuts: they work from anywhere, a text field included.
        if (e.Key == "F5") { await OnPreview(); return; }
        if (ShowCode && !(e.CtrlKey || e.MetaKey)) return;
        if (e.Key == "F8") { await OpenExpressionEditor(); return; }
        if (e.CtrlKey || e.MetaKey)
        {
            switch (e.Key.ToLowerInvariant())
            {
                case "s": await OnSave(); return;  // Ctrl+S and Ctrl+Shift+S (the Designer has no separate "save as")
                case "k": OnOpenPalette(); return;
                case "p": await OnMenuCommand("file.print"); return;
                case "l" when e.ShiftKey: await OnToggleTheme(); return;
                case "/": _shortcutsOpen = true; return;
                case "o":
                    try { await Js.InvokeVoidAsync("omniDesigner.openFile", _rootRef); }
                    catch (JSException) { }
                    catch (InvalidOperationException) { }
                    return;
            }
        }

        // The rest edit the report or the selection. Typed in a text field they edit the text instead: Backspace in
        // the property grid must erase a character, not delete the selected element.
        if (_focusInTextField || ShowCode)
        {
            return;
        }
        if (e.Key == "Escape")
        {
            if (State.IsPreviewing) { ClosePreview(); return; }
            State.SelectedElement = null;
            return;
        }
        if (e.Key == "F2" && !e.AltKey && !e.CtrlKey && !e.MetaKey && !e.ShiftKey)
        {
            await EditSelectionAsync();
            return;
        }
        if (e.Key == "Delete" || e.Key == "Backspace") { OnDeleteSelected(); return; }

        if (e.CtrlKey || e.MetaKey)
        {
            switch (e.Key.ToLowerInvariant())
            {
                case "z": await OnUndo(); return;
                case "y": await OnRedo(); return;
                case "x": OnCut(); return;
                case "c": OnCopy(); return;
                case "v": OnPaste(); return;
                case "d": DuplicateSelected(); return;
                case "a":
                    // Ctrl+A: select all elements in the active band (industry standard).
                    SelectAllInActiveBand();
                    return;
            }
        }

        // Arrow keys move EVERY selected element by the same step. Shift = 10mm coarse,
        // bare = 1mm fine. Matches Visual Studio / DevExpress / Telerik.
        if (State.SelectedElements.Count > 0
            && (e.Key == "ArrowLeft" || e.Key == "ArrowRight" || e.Key == "ArrowUp" || e.Key == "ArrowDown"))
        {
            var stepMm = e.ShiftKey ? 10.0 : 1.0;
            var moves = new List<IDesignerCommand>();
            // Confine to band — same rule as JS drag (Telerik-style). Without this clamp
            // the user could nudge an element outside its band and lose track of it.
            var pageWidthMm = State.Report.PageSetup.ContentWidth.ToMm();
            foreach (var el in State.SelectedElements)
            {
                var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(el));
                if (band is null)
                {
                    continue;
                }
                var area = BandDesignArea.For(State.Report, el);
                var bandHMm = (area?.Height ?? band.Height).ToMm();
                var elWMm = el.Width.ToMm();
                var elHMm = el.Height.ToMm();
                var maxX = Math.Max(0, (area?.Width.ToMm() ?? pageWidthMm) - elWMm);
                var maxY = Math.Max(0, bandHMm - elHMm);
                var x = el.X.ToMm();
                var y = el.Y.ToMm();
                switch (e.Key)
                {
                    case "ArrowLeft": x = Math.Clamp(x - stepMm, 0, maxX); break;
                    case "ArrowRight": x = Math.Clamp(x + stepMm, 0, maxX); break;
                    case "ArrowUp": y = Math.Clamp(y - stepMm, 0, maxY); break;
                    case "ArrowDown": y = Math.Clamp(y + stepMm, 0, maxY); break;
                }
                moves.Add(new MoveElementCommand(el, Unit.FromMm(x), Unit.FromMm(y)));
            }
            if (moves.Count > 0)
            {
                State.History.Push(new CompositeCommand("Move selection", moves));
            }
        }
    }

    // ─── JS interop callbacks ───────────────────────────────────────────────────
    /// <summary>Called from <c>omniDesigner</c> when keyboard focus enters or leaves a text field inside the
    /// Designer, so <c>OnKeyDown</c> leaves the field's keys (Backspace, arrows, Ctrl+Z…) to the field.</summary>
    [JSInvokable]
    public void OnTextFieldFocusChanged(bool inTextField) => _focusInTextField = inTextField;

    /// <summary>Called from <c>omniDesigner</c> when a pointer gesture (move/resize) commits.</summary>
    [JSInvokable]
    public Task OnGestureCommit(GesturePayload payload)
    {
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        var element = band.Elements.FirstOrDefault(e => e.Id == payload.ElementId);
        if (element is null)
        {
            return Task.CompletedTask;
        }
        var area = BandDesignArea.For(State.Report.PageSetup, band);
        var x = Unit.FromMm(payload.XMm);
        var y = Unit.FromMm(payload.YMm);
        if (payload.Kind == "move")
        {
            State.History.Push(new MoveElementCommand(element,
                area?.FitX(x, element.Width) ?? x, area?.FitY(y, element.Height) ?? y));
        }
        else if (payload.Kind == "resize")
        {
            var proposed = new Rectangle(x, y, Unit.FromMm(payload.WidthMm), Unit.FromMm(payload.HeightMm));
            var bounds = area?.Fit(proposed) ?? proposed;
            State.History.Push(new CompositeCommand("Resize element", [
                new MoveElementCommand(element, bounds.X, bounds.Y),
                new ResizeElementCommand(element, bounds.Width, bounds.Height)
            ]));
        }

        if (area is not null) return Task.CompletedTask;
        // Defensive: the JS layer clamps drag/resize so an element can't leave its band
        // (Telerik-style strict confinement). If a stray payload sneaks past it, grow the
        // band rather than truncate the element — losing user content is the worse failure.
        var elementBottomMm = element.Y.ToMm() + element.Height.ToMm();
        if (elementBottomMm > band.Height.ToMm())
        {
            band.Height = Unit.FromMm(elementBottomMm);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when a field is dropped from the data tree.</summary>
    [JSInvokable]
    public Task OnFieldDrop(FieldDropPayload payload)
    {
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        if (DropOutsideCell(band, payload.XMm, payload.YMm)) return Task.CompletedTask;
        var element = new ElementViewModel(DesignerElementKind.TextBox, Guid.NewGuid().ToString("n"))
        {
            X = Unit.FromMm(payload.XMm),
            Y = Unit.FromMm(payload.YMm),
            Width = Unit.FromMm(50),
            Height = Unit.FromMm(6),
            Name = payload.FieldName.Replace('.', '_'),
            Expression = "{Fields." + payload.FieldName + "}",
        };
        FitElementInBand(band, element);
        State.History.Push(new AddElementCommand(band, element));
        State.SelectedElement = element;
        State.ActiveBand = band;
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when a band resize handle commits.</summary>
    [JSInvokable]
    public Task OnBandResize(BandResizePayload payload)
    {
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        if (band.Kind == DesignerBandKind.Detail && State.Report.PageSetup.Labels is not null)
        {
            return Task.CompletedTask;
        }
        // Floor: never shrink below the bottom edge of the lowest element in this band.
        // Crystal Reports / SSRS / DevExpress all clamp the band-resize handle here — going
        // below would leave elements visually overflowing into the next band.
        double elementsFloorMm = 0;
        foreach (var el in band.Elements)
        {
            var bottom = el.Y.ToMm() + el.Height.ToMm();
            if (bottom > elementsFloorMm)
            {
                elementsFloorMm = bottom;
            }
        }
        var minH = Math.Max(2, elementsFloorMm);
        var newH = Unit.FromMm(Math.Max(minH, payload.HeightMm));
        if (newH != band.Height)
        {
            band.Height = newH;
        }
        return Task.CompletedTask;
    }

    private bool DropOutsideCell(BandViewModel band, double x, double y)
        => BandDesignArea.For(State.Report.PageSetup, band) is { } area
            && (x < 0 || y < 0 || x >= area.Width.ToMm() || y >= area.Height.ToMm());

    // A zoom change re-rasterizes the preview at the new density: a 96-DPI image enlarged to 200% blurs.
    private void OnPreviewZoomChanged(int zoom)
    {
        _previewZoom = zoom;
        if (_previewPages is Services.PreviewPageCache pages)
        {
            pages.SetScale(_devicePixelRatio * zoom / 100.0);
        }
    }

    /// <summary>Called from <c>omniDesigner</c> when the user wheel-scrolls with Ctrl
    /// held inside the canvas. Routes to the active surface — design canvas adjusts
    /// <c>State.Zoom</c> (0.25–4.0); preview mode adjusts <c>_previewZoom</c> (25–400%).
    /// Both ranges intentionally mirror their corresponding toolbar buttons.</summary>
    [JSInvokable]
    public Task OnZoomDelta(double delta)
    {
        if (State.IsPreviewing)
        {
            // delta is the same fractional step used by the design canvas (~0.10 or ~0.25);
            // multiply by 100 to land in the preview's integer-percent space.
            OnPreviewZoomChanged(Math.Clamp(_previewZoom + (int)Math.Round(delta * 100), 25, 400));
            StateHasChanged();
        }
        else
        {
            State.Zoom = Math.Clamp(State.Zoom + delta, 0.25, 4.0);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when the marquee finishes — receives the ids
    /// of all elements caught under the rectangle.</summary>
    [JSInvokable]
    public Task OnMarqueeSelect(string[] elementIds)
    {
        var all = State.Report.Bands.SelectMany(b => b.Elements).ToDictionary(e => e.Id);
        var picked = elementIds.Where(all.ContainsKey).Select(id => all[id]).ToList();
        if (picked.Count == 0)
        {
            State.ClearSelection();
        }
        else
        {
            State.SelectMany(picked);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> on Shift+click to toggle multi-selection.</summary>
    [JSInvokable]
    public Task OnShiftClickElement(string elementId)
    {
        var el = State.Report.Bands.SelectMany(b => b.Elements).FirstOrDefault(e => e.Id == elementId);
        if (el is not null)
        {
            State.ToggleSelection(el);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when a toolbox item is dropped on a band.</summary>
    [JSInvokable]
    public Task OnToolboxDrop(DropPayload payload)
    {
        var component = State.Components.Find(payload.Kind);
        var kind = DesignerElementKind.External;
        if (component is null && (!Enum.TryParse(payload.Kind, out kind) || !Enum.IsDefined(kind) || kind == DesignerElementKind.External))
        {
            return Task.CompletedTask;
        }
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        if (DropOutsideCell(band, payload.XMm, payload.YMm)) return Task.CompletedTask;
        var x = Unit.FromMm(payload.XMm);
        var y = Unit.FromMm(payload.YMm);
        var element = component is null ? NewElement(kind, x, y) : NewComponent(component, x, y);
        FitElementInBand(band, element);
        State.History.Push(new AddElementCommand(band, element));
        State.SelectedElement = element;
        State.ActiveBand = band;
        return Task.CompletedTask;
    }

    private async Task OnMenuCommand(string id)
    {
        switch (id)
        {
            case "file.new": await OnNewTab(); break;
            case "file.save": await OnSave(); break;
            case "file.saveas": await OnSave(); break;
            case "file.repjson":
                if (await FlushCodeAsync())
                    await Js.InvokeVoidAsync("omniViewer.download", State.Report.Name + ".repjson", "application/json", State.SaveRepJson());
                break;
            // RDL export is a definition serializer, not a render exporter — handle it before the generic
            // file.export.* case (which would look "rdl" up in the render registry and find nothing).
            case "file.export.rdl": await OnExportRdl(); break;
            // file.export.<format> — looks up the format in the registry and exports.
            // The pattern is generic: any new exporter registered in DI becomes
            // automatically available as a palette command via its Format slug, no
            // case label needs adding here.
            case var s when s.StartsWith("file.export.", StringComparison.OrdinalIgnoreCase):
                {
                    var format = s["file.export.".Length..];
                    var registry = Services.GetService(typeof(Reporting.Designer.Blazor.Services.IExporterRegistry))
                                   as Reporting.Designer.Blazor.Services.IExporterRegistry;
                    var desc = registry?.Find(format);
                    if (desc is null)
                    {
                        _alert = new("Export failed", T("The '{0}' format is not registered in this host.", format));
                    }
                    else
                    {
                        await ExportFromMenuAsync(desc);
                    }
                    break;
                }
            case "file.print":
                // Same rule as the menu exports: print only what this request prepared, never during an export.
                if (_exportingFormat is null && await PreviewAsync())
                {
                    await OnPrint();
                }
                break;
            case "edit.undo": await OnUndo(); break;
            case "edit.redo": await OnRedo(); break;
            case "edit.cut": OnCut(); break;
            case "edit.copy": OnCopy(); break;
            case "edit.paste": OnPaste(); break;
            case "edit.delete": OnDeleteSelected(); break;
            case "edit.duplicate": DuplicateSelected(); break;
            case "edit.selectall": SelectAllInActiveBand(); break;
            case "view.grid": State.GridVisible = !State.GridVisible; break;
            case "view.snap": State.SnapToGrid = !State.SnapToGrid; break;
            case "view.rulers": State.RulersVisible = !State.RulersVisible; break;
            case "view.theme": await OnToggleTheme(); break;
            case "view.zoomin": State.Zoom = Math.Min(4.0, State.Zoom + 0.1); break;
            case "view.zoomout": State.Zoom = Math.Max(0.25, State.Zoom - 0.1); break;
            case "view.zoom100": State.Zoom = 1.0; break;
            case "view.preview": await OnPreview(); break;
            // insert.<kind> for every element kind of the toolbox (DesignerCommandCatalog lists them all).
            case var s when s.StartsWith("insert.", StringComparison.Ordinal)
                            && Enum.TryParse<DesignerElementKind>(s["insert.".Length..], ignoreCase: true, out var kind):
                OnInsert(kind);
                break;
            case "file.open":
                try { await Js.InvokeVoidAsync("omniDesigner.openFile", _rootRef); }
                catch (JSException) { }
                break;
            case "arrange.align.left": Align(AlignOp.Left); break;
            case "arrange.align.centerh": Align(AlignOp.CenterH); break;
            case "arrange.align.right": Align(AlignOp.Right); break;
            case "arrange.align.top": Align(AlignOp.Top); break;
            case "arrange.align.middlev": Align(AlignOp.MiddleV); break;
            case "arrange.align.bottom": Align(AlignOp.Bottom); break;
            case "arrange.distribute.h": Align(AlignOp.DistributeH); break;
            case "arrange.distribute.v": Align(AlignOp.DistributeV); break;
            case "arrange.size.width": Align(AlignOp.SameWidth); break;
            case "arrange.size.height": Align(AlignOp.SameHeight); break;
            case "arrange.size.both": Align(AlignOp.SameBoth); break;
            case "arrange.order.front": BringToFront(); break;
            case "arrange.order.forward": ChangeZOrder(+1); break;
            case "arrange.order.backward": ChangeZOrder(-1); break;
            case "arrange.order.back": SendToBack(); break;
            case "report.parameters": _leftPanel?.ShowParameters(); break;
            case "report.pagesetup": _pageSetupOpen = true; break;
            case "report.code": OpenScripts(); break;
            case "report.validate": ValidateExpressions(); break;
            // RDL band properties dialog — opens for the currently active band, falling
            // back to the Detail band when nothing is selected (the dialog itself adapts
            // to the band kind).
            case "report.bandprops":
                {
                    var target = State.ActiveBand ?? State.Report.FindBand(DesignerBandKind.Detail);
                    if (target is not null)
                    {
                        OpenBandProperties(target);
                    }
                    break;
                }
            case "help.shortcuts": _shortcutsOpen = true; break;
            case "help.about": _aboutOpen = true; break;
            default:
                // A command id nobody routes is a bug in the command list, not something to ignore silently.
                _alert = new("Unknown command", T("The command '{0}' is unavailable in this designer.", id));
                break;
        }
    }

    // The palette runs the same commands as the menus, through the same dispatcher. Closing it removes the focused
    // search box, so focus goes back to the root, where the shortcuts live; a command that opens a dialog moves it
    // on into that dialog afterwards (the dialog focuses itself after this component's render).
    private async Task OnPaletteCommand(string id)
    {
        State.CommandPaletteOpen = false;
        const string prefix = PropertyEditing.Search.PropertySearchCatalog.Prefix;
        if (id.StartsWith(prefix, StringComparison.Ordinal))
        {
            _rightPanel?.RevealProperty(id[prefix.Length..]);
            return;
        }
        _focusRootPending = true;
        await OnMenuCommand(id);
    }

    private void OnPaletteClosed()
    {
        State.CommandPaletteOpen = false;
        _focusRootPending = true;
    }

    private readonly Reporting.Designer.Blazor.Services.DesignerFocusScope _focusScope = new();
    private bool _focusRootPending;

    // Set by designer.js (focusin), not by the render: the key event carries no target, so the JS side reports it.
    private bool _focusInTextField;

    private bool _shortcutsOpen;

    // Menus, palette and shortcuts dialog render this one list (see DesignerCommandCatalog).
    private IReadOnlyList<Reporting.Designer.Blazor.Services.DesignerCommand> _commands = [];

    private void SelectAllInActiveBand()
    {
        var band = State.ActiveBand ?? State.Report.FindBand(DesignerBandKind.Detail);
        if (band is not null && band.Elements.Count > 0)
        {
            State.SelectMany(band.Elements);
        }
    }

    // Design-time check of every element's expression template (brace balance, unknown fields and parameters) -
    // the same rules as the status bar's error count, listed per element so the author can find each one.
    private void ValidateExpressions()
    {
        var problems = ExpressionProblems().ToList();
        _alert = problems.Count == 0
            ? new(T("Validation"), T("No errors found in element expressions."), IsError: false)
            : new(T("Validation"), T("Invalid expressions ({0}):", problems.Count), problems);
    }

    private IReadOnlyList<string> _previewDiagnostics = [];
    private CancellationTokenSource? _previewCancellation;
    private long _previewGeneration;
    private ReportDefinitionViewModel? _visibleReport;
    private DocumentTab? _visibleTab;
    private void OnDesignerChanged()
    {
        _layoutDiagnostics = null;
        if (!ReferenceEquals(_visibleTab, State.ActiveTab) || !ReferenceEquals(_visibleReport, State.Report))
        {
            foreach (var (key, child) in _childTabs)
            {
                if (!State.Tabs.Contains(child.Tab) || child.Tab.Report != child.Report)
                {
                    _childTabs.Remove(key);
                }
            }
            if (_componentEdit is not null)
            {
                _componentEdit = null;
                _expressionEditorOpen = false;
                _expressionDraft = null;
                _bindingPath = null;
            }
            _visibleTab = State.ActiveTab;
            _visibleReport = State.Report;
            _measureIndex = null;
            _previewGeneration++;
            _previewCancellation?.Cancel();
            _paramPromptTcs?.TrySetResult(null);
            _paramPromptOpen = false;
            _printDialogOpen = false;
            _previewDiagnostics = [];
            _previewPages = [];
            _previewPrepared?.Dispose();
            _previewPrepared = null;
            _previewCurrentPage = 0;
            _expressionEditorOpen = false;
            _dsEditorOpen = false;
        }
        StateHasChanged();
    }

}
