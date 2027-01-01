using Reporting.Components;
using System.Collections.ObjectModel;
using Reporting.Geometry;
using Reporting.Serialization;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>
/// Root state of the designer: open documents, the active tab, command history, selection
/// and a few session-level flags (snap, zoom, theme, preview).
/// </summary>
public sealed partial class DesignerState : Notifying
{
    public ReportComponentCatalog Components { get; init; } = ReportComponentCatalog.Empty;

    public DesignerState()
        : this(new ReportDefinitionViewModel("Untitled")) { }

    public DesignerState(ReportDefinitionViewModel report)
    {
        var initial = new DocumentTab(report.Name + ReportFormats.PackageExtension, report);
        Tabs.Add(initial);
        _activeTab = initial;
        SubscribeTab(initial);

        // Seed a single sample data source — hosts can replace via Replace*Catalog().
        DataSources.Add(DesignerDataSource.SampleVendas);
        Parameters.Add(new("DataInicio", DesignerFieldType.Date, "2025-10-01"));
        Parameters.Add(new("DataFim", DesignerFieldType.Date, "2025-10-31"));
        initial.IsDirty = false;
    }

    public ObservableCollection<DocumentTab> Tabs { get; } = [];

    private DocumentTab _activeTab = default!;
    public DocumentTab ActiveTab
    {
        get => _activeTab;
        set
        {
            if (ReferenceEquals(_activeTab, value)) return;
            ClearSelection();
            EditingGroup = null;
            _activeTab = value;
            _activeBand = null;
            IsPreviewing = false;
            RaiseChanged();
        }
    }

    /// <summary>The active document's report. Convenience proxy.</summary>
    public ReportDefinitionViewModel Report => _activeTab.Report;

    public CommandHistory History => ActiveTab.History;

    public ObservableCollection<DesignerDataSource> DataSources => ActiveTab.DataSources;

    /// <summary>Master→detail relationships between data sources. Drives the Relations panel
    /// in the data tree and is consumed by the runtime to filter child rows for each parent.</summary>
    public ObservableCollection<DesignerRelation> Relations => ActiveTab.Relations;
    public ObservableCollection<DesignerParameter> Parameters => ActiveTab.Parameters;

    /// <summary>Report-level computed variables (RDL <c>&lt;Variables&gt;</c>). Edited in the left panel
    /// and built into <see cref="ReportDefinition.Variables"/>.</summary>
    public ObservableCollection<DesignerVariable> Variables => ActiveTab.Variables;

    public IEnumerable<DesignerField> ActiveFields
        => DataSources.SelectMany(ds => ds.Fields);

    private ElementViewModel? _selectedElement;
    public ElementViewModel? SelectedElement
    {
        get => _selectedElement;
        set
        {
            if (ReferenceEquals(_selectedElement, value)) return;
            // Clear all multi-selection when single-set is used.
            foreach (var s in _selectedElements) s.IsSelected = false;
            _selectedElements.Clear();
            _selectedElement = value;
            if (_selectedElement is not null)
            {
                _selectedElement.IsSelected = true;
                _selectedElements.Add(_selectedElement);
                // Auto-promote the element's band as the active band. Click-to-add and
                // paste both honour ActiveBand, so this keeps insertion consistent with
                // the user's current focus without an extra click on the band strip.
                FollowSelection(_selectedElement);
            }
            RaiseChanged();
        }
    }

    private readonly ObservableCollection<ElementViewModel> _selectedElements = new();
    /// <summary>Live read-only view of the multi-selection. <see cref="SelectedElement"/> is
    /// always the FIRST entry (last one toggled); operations that target many elements (align,
    /// distribute, change property) iterate this set.</summary>
    public IReadOnlyList<ElementViewModel> SelectedElements => _selectedElements;

    public void ToggleSelection(ElementViewModel element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.ParentElement != EditingGroup) ClearSelection();
        FollowSelection(element);
        if (_selectedElements.Contains(element))
        {
            _selectedElements.Remove(element);
            element.IsSelected = false;
            // Re-anchor SelectedElement to the next remaining element (if any).
            _selectedElement = _selectedElements.Count > 0 ? _selectedElements[^1] : null;
        }
        else
        {
            _selectedElements.Add(element);
            element.IsSelected = true;
            _selectedElement = element;
        }
        RaiseChanged();
    }

    public void SelectMany(IEnumerable<ElementViewModel> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        foreach (var s in _selectedElements) s.IsSelected = false;
        _selectedElements.Clear();
        foreach (var e in elements)
        {
            if (_selectedElements.Count == 0) FollowSelection(e);
            if (EditingGroup != e.ParentElement) continue;
            _selectedElements.Add(e);
            e.IsSelected = true;
        }
        _selectedElement = _selectedElements.Count > 0 ? _selectedElements[^1] : null;
        RaiseChanged();
    }

    public void ClearSelection()
    {
        foreach (var s in _selectedElements) s.IsSelected = false;
        _selectedElements.Clear();
        _selectedElement = null;
        RaiseChanged();
    }

    private bool _snapToGrid = true;
    public bool SnapToGrid { get => _snapToGrid; set => Set(ref _snapToGrid, value); }

    private Unit _gridStep = Unit.FromMm(1);
    public Unit GridStep { get => _gridStep; set => Set(ref _gridStep, value); }

    private double _zoom = 1.0;
    public double Zoom { get => _zoom; set => Set(ref _zoom, Math.Clamp(value, 0.25, 4.0)); }

    private string _theme = "light";
    /// <summary>"light" or "dark" — drives <c>data-theme</c> on the root.</summary>
    public string Theme { get => _theme; set => Set(ref _theme, value == "dark" ? "dark" : "light"); }

    private bool _isPreviewing;
    public bool IsPreviewing { get => _isPreviewing; set => Set(ref _isPreviewing, value); }

    private bool _commandPaletteOpen;
    public bool CommandPaletteOpen { get => _commandPaletteOpen; set => Set(ref _commandPaletteOpen, value); }

    private bool _formVisible = true;
    public bool FormVisible { get => _formVisible; set => Set(ref _formVisible, value); }
    private bool _gridVisible = true;
    public bool GridVisible { get => _gridVisible; set => Set(ref _gridVisible, value); }

    private bool _rulersVisible = true;
    /// <summary>Toolbar "Régua" toggle — mostra/oculta as réguas do canvas.</summary>
    public bool RulersVisible { get => _rulersVisible; set => Set(ref _rulersVisible, value); }

    private BandViewModel? _activeBand;
    /// <summary>The "focused" band — receives paste, toolbox clicks, and palette insertion
    /// commands. Auto-updates to the band of the selected element. Null = no band focus
    /// (falls back to Detail). Set by clicking on a band strip or empty band area.</summary>
    public BandViewModel? ActiveBand
    {
        get => _activeBand;
        set
        {
            if (EditingGroup is not null && value != _activeBand) EnterGroup(null);
            Set(ref _activeBand, value);
        }
    }

    /// <summary>Internal clipboard for cut/copy/paste. Holds the whole copied selection (one or many elements),
    /// so a multi-selection cut/copy round-trips. Empty = nothing to paste.</summary>
    public IReadOnlyList<ElementViewModel> Clipboard { get; set; } = [];

    /// <summary>Optional in-memory data the host supplies so the Designer's <b>preview</b> can
    /// render data-bound elements (charts, map, tablix, …) without a live database — e.g. the
    /// sandbox loading a code-first sample's own <c>Report.DataSources</c>. The preview pipeline
    /// merges it into the runtime registry; DB-materialised sources of the same name take
    /// precedence. Cleared automatically whenever the active report is replaced.</summary>
    public Reporting.DataSources.DataSourceRegistry? PreviewDataRegistry { get => ActiveTab.PreviewDataRegistry; set => ActiveTab.PreviewDataRegistry = value; }

    /// <summary>Supplies application-owned preview rows when a definition is loaded, including from REPX.</summary>
    public Func<ReportDefinition, Reporting.DataSources.DataSourceRegistry?>? ResolvePreviewDataSources { get; init; }

    public bool IsDirty => ActiveTab.IsDirty;

    public void ToggleTheme() => Theme = Theme == "dark" ? "light" : "dark";

    /// <summary>Replaces the active tab's report (e.g. on Load / New).</summary>
    public void ReplaceActiveReport(ReportDefinitionViewModel newReport)
    {
        ArgumentNullException.ThrowIfNull(newReport);
        UnsubscribeTab(_activeTab);
        _activeTab.Report = newReport;
        // The tab is named after what it holds: opening "Vendas por Cliente" must not leave it as "Untitled.omnireport".
        // A file opened from disk is renamed to the file's own name afterwards (see ReportDesigner.OnLoadFile).
        _activeTab.FileName = (string.IsNullOrWhiteSpace(newReport.Name) ? "Untitled" : newReport.Name) + ReportFormats.PackageExtension;
        SubscribeTab(_activeTab);
        ClearSelection();
        ActiveBand = null;
        IsPreviewing = false;
        DataSources.Clear();
        Relations.Clear();
        Parameters.Clear();
        Variables.Clear();
        ActiveTab.ParameterValues.Clear();
        History.Clear();
        _activeTab.IsDirty = false;
        PreviewDataRegistry = null; // stale preview data no longer matches the new report
        RaiseChanged();
    }

    /// <summary>Adds a new empty tab and makes it active.</summary>
    public DocumentTab OpenNewDocument(string name = "Untitled")
    {
        var report = new ReportDefinitionViewModel(name);
        var tab = new DocumentTab(name + ReportFormats.PackageExtension, report);
        OpenTab(tab);
        return tab;
    }

    internal void OpenTab(DocumentTab tab)
    {
        Tabs.Add(tab);
        SubscribeTab(tab);
        ActiveTab = tab;
    }

    /// <summary>Closes a tab. The active tab can't be closed if it's the last one.</summary>
    public void CloseTab(DocumentTab tab)
    {
        if (Tabs.Count <= 1) return;
        var idx = Tabs.IndexOf(tab);
        if (idx < 0) return;
        UnsubscribeTab(tab);
        Tabs.RemoveAt(idx);
        tab.Dispose();
        if (ReferenceEquals(tab, _activeTab))
        {
            ActiveTab = Tabs[Math.Max(0, idx - 1)];
        }
        else
        {
            RaiseChanged();
        }
    }

    /// <summary>Loads an Omni.Report or legacy definition and replaces the active tab's report — including the
    /// embedded data sources and master-detail relations (when present).</summary>
    public void Load(byte[] repxBytes)
    {
        ArgumentNullException.ThrowIfNull(repxBytes);
        LoadDefinition(ReportFormats.Read(repxBytes, out var extension, Components));
        ActiveTab.FileName = Path.ChangeExtension(ActiveTab.FileName, extension);
    }

    /// <summary>Opens the legacy REPJSON definition using the same component catalog as REPX.</summary>
    public void LoadRepJson(byte[] bytes)
    {
        LoadDefinition(new RepJsonSerializer(Components).LoadFromBytes(bytes));
        ActiveTab.FileName = Path.ChangeExtension(ActiveTab.FileName, ".repjson");
    }

    /// <summary>Serializes a copy of the active report as a native JSON definition.</summary>
    public byte[] SaveRepJson() => new RepJsonSerializer(Components).SaveToBytes(BuildDefinition());

    /// <summary>Optional report definition interchange for this designer.</summary>
    public IRdlAdapter? RdlAdapter { get; set; }

    internal IRdlAdapter RequireRdl() => RdlAdapter ?? throw new InvalidOperationException("RDL support is not registered.");

    /// <summary>Loads an RDL (<c>.rdl</c>) blob via the RDL importer and replaces the active tab's report
    /// (same restore path as <see cref="Load"/> — data sources, relations, parameters, variables).</summary>
    public void LoadRdl(byte[] rdlBytes) => LoadRdl(rdlBytes, false);

    public string? LoadRdl(byte[] rdlBytes, bool strictMode)
    {
        ArgumentNullException.ThrowIfNull(rdlBytes);
        var definition = RequireRdl().Import(rdlBytes, strictMode);
        LoadDefinition(definition);
        return definition.Metadata.TryGetValue("ImportWarnings", out var warnings) ? warnings : null;
    }

    /// <summary>Loads a complete immutable definition and restores its document catalogs.</summary>
    public void LoadDefinition(ReportDefinition definition)
    {
        ReplaceActiveReport(ReportDefinitionViewModel.FromDefinition(definition));

        ActiveTab.RestoreCatalogs(definition, ResolvePreviewDataSources?.Invoke(definition));
    }

    // Prepare the entire tab before publishing it. A failing host resolver or invalid
    // catalog must leave the previous tab, selection and preview untouched.
    internal DocumentTab PrepareTab(ReportDefinition definition)
    {
        var model = ReportDefinitionViewModel.FromDefinition(definition);
        var tab = new DocumentTab(model.Name + ReportFormats.PackageExtension, model);
        try
        {
            tab.RestoreCatalogs(definition, ResolvePreviewDataSources?.Invoke(definition));
            return tab;
        }
        catch
        {
            tab.Dispose();
            throw;
        }
    }

    /// <summary>Saves the current document using its selected format and marks it clean.</summary>
    public byte[] Save()
    {
        var bytes = ReportFormats.ForFile(ActiveTab.FileName, Components).SaveToBytes(BuildDefinition());
        _activeTab.IsDirty = false;
        RaiseChanged();
        return bytes;
    }

    /// <summary>Exports the current definition without changing the tab or save state.</summary>
    public byte[] SaveOmniJson() => new OmniJsonSerializer(Components).SaveToBytes(BuildDefinition());

    /// <summary>Exports a package without changing the tab or save state.</summary>
    public byte[] SavePackage() => new OmniPackageSerializer(Components).SaveToBytes(BuildDefinition());

    /// <summary>Serializes the active tab's report definition to an RDL (<c>.rdl</c>) byte array via the RDL
    /// exporter (the native model is the source of truth; RDL is an interop projection — see docs/spec §8).</summary>
    public byte[] SaveRdl() => SaveRdl(false, out _);

    public byte[] SaveRdl(bool strictMode, out IReadOnlyList<string> warnings)
    {
        return RequireRdl().Export(BuildDefinition(), strictMode, out warnings);
    }

    /// <summary>Builds the immutable <see cref="ReportDefinition"/> with the designer's
    /// current data sources and master-detail relations attached.</summary>
    public ReportDefinition BuildDefinition() => ActiveTab.BuildDefinition();

    private void SubscribeTab(DocumentTab tab)
    {
        tab.Changed += OnTabChanged;
        tab.History.Changed += OnHistoryChanged;
    }

    private void UnsubscribeTab(DocumentTab tab)
    {
        tab.Changed -= OnTabChanged;
        tab.History.Changed -= OnHistoryChanged;
    }

    private void OnTabChanged() => RaiseChanged();

    // Undo and redo can take a selected element out of the document (undoing an insert or a paste, redoing a
    // delete). A selection still pointing at it leaves a detached view model editable in the property grid, where
    // edits go nowhere, so whatever left the document leaves the selection too.
    private void OnHistoryChanged()
    {
        if (EditingGroup is not null && !Report.AllElements().Contains(EditingGroup))
            EnterGroup(null);
        if (_selectedElement is not null && Report.AllElements().Contains(_selectedElement))
            FollowSelection(_selectedElement);
        if (_selectedElements.Count == 0)
        {
            return;
        }
        var attached = Report.AllElements().ToHashSet();
        var detached = _selectedElements.Where(element => !attached.Contains(element)).ToList();
        if (detached.Count == 0)
        {
            return;
        }
        foreach (var element in detached)
        {
            _selectedElements.Remove(element);
            element.IsSelected = false;
        }
        _selectedElement = _selectedElements.Count > 0 ? _selectedElements[^1] : null;
        RaiseChanged();
    }
}
