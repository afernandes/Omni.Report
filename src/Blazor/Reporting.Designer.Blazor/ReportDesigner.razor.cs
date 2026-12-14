using Reporting.Serialization;
using Reporting.Components;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Features.Commands;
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
    private Features.Preview.PreviewSession _preview = default!;
    private bool _replaceColorsOpen;
    private bool _pageSetupOpen;
    private bool _expressionEditorOpen;
    private bool _aboutOpen;
    private ElementReference _rootRef;

    // ── Parameter prompt cache (per session) ──────────────────────────────────
    /// <summary>Runtime parameter values supplied by the user via <see cref="ParameterPromptDialog"/>.
    /// Cached for the duration of the session so subsequent previews/exports don't re-ask.</summary>
    private Dictionary<string, string?> _paramValues => State.ActiveTab.ParameterValues;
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

    /// <summary>Band properties dialog opened from the band context menu.</summary>
    private bool _bandPropsOpen;
    private BandViewModel? _bandPropsEditing;

    protected override void OnInitialized()
    {
        State = InitialState ?? new DesignerState();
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

    private void ToggleSelectedProperty(bool locked)
    {
        if (!locked && !_selection.CanEdit) return;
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

    private readonly string _fontRules = string.Concat(
        Reporting.Fonts.ReportFonts.Current?.Faces.Select(Reporting.Fonts.ReportFontCss.Rule) ?? []);

    private int TotalElementCount => State.Report.Bands.Sum(b => b.Elements.Count);

    /// <summary>Counts how many elements have validation errors in their expression.
    /// Computed each render — costs O(elements × tokens) which is negligible in practice.</summary>
    private int TotalExpressionErrors => _problemsOpen ? _issues.Count(i => i.Severity == Layout.Analysis.IssueSeverity.Error) : ExpressionProblems().Count();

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
        var count = State.SelectedElements.Count;
        _ctxItems = new[]
        {
            CommandItem("edit.component"),
            CommandItem("edit.cut", count > 1 ? T("Cut ({0})", count) : null),
            CommandItem("edit.copy", count > 1 ? T("Copy ({0})", count) : null),
            CommandItem("edit.duplicate"),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("arrange.order.front"), CommandItem("arrange.order.forward"),
            CommandItem("arrange.order.backward"), CommandItem("arrange.order.back"),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("arrange.band.horizontal"), CommandItem("arrange.band.vertical"),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("arrange.align.left"), CommandItem("arrange.align.centerh"), CommandItem("arrange.align.right"),
            CommandItem("arrange.size.width"), CommandItem("arrange.size.height"), CommandItem("arrange.size.both"),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("edit.lock", element.IsLocked ? T("Unlock") : T("Lock")),
            CommandItem("edit.visibility", element.IsVisible ? T("Hide") : T("Show")),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("edit.delete")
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
            CommandItem("insert.label", T("Insert label here")),
            CommandItem("insert.textbox", T("Insert text box here")),
            CommandItem("edit.paste", T("Paste here")),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("edit.selectall"),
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
        items.Add(CommandItem("report.pagesetup"));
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
            CommandItem("edit.paste"),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("view.grid", State.GridVisible ? T("Hide grid") : T("Show grid")),
            CommandItem("view.snap", State.SnapToGrid ? T("Disable snapping") : T("Enable snapping")),
            ContextMenu.ContextMenuItem.Separator(),
            CommandItem("report.pagesetup"),
            CommandItem("view.preview"),
        };
        ShowContextMenu(clientX, clientY);
    }

    private ContextMenu.ContextMenuItem CommandItem(string id, string? title = null)
    {
        var command = _commands.First(c => c.Id == id);
        return new()
        {
            Label = title ?? command.Title,
            Shortcut = command.Shortcut,
            IsDisabled = command.DisabledReason?.Invoke() is not null,
            IsDanger = id == "edit.delete",
            OnClick = EventCallback.Factory.Create(this, () => OnMenuCommand(id))
        };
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
        _drawer = null;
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
        if (element.IsTextStyled && _resources?.FontOptions.DefaultFont is { } font)
        {
            element.FontFamily = font.Family;
            element.FontSize = font.Size;
            element.IsBold = font.Style.HasFlag(Reporting.Styling.FontStyle.Bold);
            element.IsItalic = font.Style.HasFlag(Reporting.Styling.FontStyle.Italic);
            element.IsUnderline = font.Style.HasFlag(Reporting.Styling.FontStyle.Underline);
            element.IsStrikethrough = font.Style.HasFlag(Reporting.Styling.FontStyle.Strikeout);
        }
        return element;
    }

    private Features.Commands.SelectionCommands _selection = default!;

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
        else if (State.SelectedElements.Count > 1 && _bindingPath is { } commonPath)
        {
            Features.Formatting.SelectionEdit.Apply(State.SelectedElements, State.History, "Edit selection expression",
                item => item.SetPropertyExpression(commonPath, expression));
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

    private readonly Reporting.Designer.Blazor.Services.DesignerFocusScope _focusScope = new();
    private bool _focusRootPending;

    // Set by designer.js (focusin), not by the render: the key event carries no target, so the JS side reports it.
    private bool _focusInTextField;

    private bool _shortcutsOpen;

    // Menus, palette and shortcuts dialog render this one list (see DesignerCommandCatalog).
    private IReadOnlyList<Reporting.Designer.Blazor.Services.DesignerCommand> _commands = [];

    // Design-time check of every element's expression template (brace balance, unknown fields and parameters) -
    // the same rules as the status bar's error count, listed per element so the author can find each one.
    private void ValidateExpressions()
    {
        var problems = ExpressionProblems().ToList();
        _alert = problems.Count == 0
            ? new(T("Validation"), T("No errors found in element expressions."), IsError: false)
            : new(T("Validation"), T("Invalid expressions ({0}):", problems.Count), problems);
    }

    private void OnDesignerChanged()
    {
        _layoutDiagnostics = null;
        if (_problemsOpen) _ = AnalyzeAsync(true);
        StateHasChanged();
    }

    private void OnActiveDocumentChanged()
    {
        _componentEdit = null;
        _expressionDraft = null;
        _bindingPath = null;
        _issues = [];
        _output.Reset();
        _measureIndex = null;
        _preview.Reset();
        _expressionEditorOpen = false;
        _dsEditorOpen = false;
    }
}
