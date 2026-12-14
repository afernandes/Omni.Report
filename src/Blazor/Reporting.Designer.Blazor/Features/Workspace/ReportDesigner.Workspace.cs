using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Workspace;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    [Parameter] public string PreferencesKey { get; set; } = "default";

    private DesignerResources _resources = default!;
    private WorkspacePreferences _preferences = new();
    private bool _workspaceDialog;
    private bool _maximized;
    private bool _compact;
    private string? _drawer;
    private string? _fitMode = "auto";
    private bool _phone;
    private bool _shortScreen;
    private bool _coarse;
    private bool _pan;
    private bool _documentsOpen;
    private bool _mobileRulers;
    private string? _panel;
    private bool ShowRulers => _phone ? _mobileRulers : State.RulersVisible;
    private string? _pendingFit;
    private IDesignerPreferencesStore? _preferencesStore;

    private string WorkspaceClass => string.Join(' ', new[]
    {
        _phone ? "phone" : null,
        _shortScreen ? "short-screen" : null,
        _coarse ? "touch-input" : null,
        _pan ? "pan-mode" : null,
        _bandsHidden ? "hide-band-labels" : null,
        State.IsPreviewing ? "reading" : ShowCode ? "coding" : "editing",
        State.SelectedElement is null ? "no-selection" : null,
        _maximized || _preferences.LeftCollapsed ? "left-closed" : null,
        _maximized || _preferences.RightCollapsed ? "right-closed" : null,
        _drawer is null ? null : "drawer-" + _drawer,
        _preferences.ShowMargins ? null : "hide-margins",
        _preferences.ShowBoundaries ? null : "hide-boundaries",
        _preferences.ShowGuides ? null : "hide-guides",
        _preferences.ShowHidden ? null : "hide-invisible"
    }.Where(value => value is not null));

    private async Task InitializeWorkspaceAsync()
    {
        _preferencesStore = Services.GetService<IDesignerPreferencesStore>();
        WorkspacePreferences? stored = null;
        try
        {
            stored = _preferencesStore is null
                ? await Js.InvokeAsync<WorkspacePreferences?>("omniDesigner.readPreferences", PreferencesKey)
                : await _preferencesStore.LoadAsync(PreferencesKey);
        }
        catch (Exception error) when (error is not JSDisconnectedException)
        {
            _alert = new("Workspace", T("Could not load preferences.") + " " + error.Message);
        }
        SetWorkspace(stored ?? _preferences with
        {
            ShowGrid = State.GridVisible, Snap = State.SnapToGrid, ShowRulers = State.RulersVisible,
            GridMillimeters = Math.Round(State.GridStep.ToMm(), 1)
        });
        await Js.InvokeVoidAsync("omniDesigner.observeWorkspace", _rootRef, _selfRef);
        StateHasChanged();
    }

    private void SetWorkspace(WorkspacePreferences value)
    {
        _preferences = value.Normalize();
        _resources.Favorites.Clear();
        _resources.Favorites.UnionWith(_preferences.FavoritePaths);
        State.GridStep = Unit.FromMm(_preferences.GridMillimeters);
        State.GridVisible = _preferences.ShowGrid;
        State.SnapToGrid = _preferences.Snap;
        State.RulersVisible = _preferences.ShowRulers;
    }

    private async Task ApplyWorkspaceAsync(WorkspacePreferences value)
    {
        SetWorkspace(value);
        if (_workspaceDialog) CloseWorkspace();
        try
        {
            if (_preferencesStore is null)
                await Js.InvokeVoidAsync("omniDesigner.writePreferences", PreferencesKey, _preferences);
            else
                await _preferencesStore.SaveAsync(PreferencesKey, _preferences);
        }
        catch (Exception error) when (error is not JSDisconnectedException)
        {
            _alert = new("Workspace", T("Could not save preferences.") + " " + error.Message);
        }
    }

    private void CloseWorkspace()
    {
        _workspaceDialog = false;
        _focusRootPending = true;
    }

    private async Task ResetWorkspaceAsync()
    {
        _drawer = null;
        _maximized = false;
        _mobileRulers = _pan = false;
        FitCanvas("auto");
        await Js.InvokeVoidAsync("omniDesigner.resetPanels", _rootRef);
        await ApplyWorkspaceAsync(new());
    }

    private async Task TogglePanelAsync(string side)
    {
        var wasMaximized = _maximized;
        _maximized = false;
        if (_compact)
        {
            _drawer = _drawer == side ? null : side;
            if (_drawer is null) _focusRootPending = true;
            return;
        }
        await ApplyWorkspaceAsync(side == "left"
            ? _preferences with { LeftCollapsed = !wasMaximized && !_preferences.LeftCollapsed }
            : _preferences with { RightCollapsed = !wasMaximized && !_preferences.RightCollapsed });
    }

    [JSInvokable]
    public Task CommitTouchZoom(double value) => InvokeAsync(() =>
    {
        if (double.IsFinite(value)) SetZoom(value);
        StateHasChanged();
    });

    private void SetZoom(double value)
    {
        _pendingFit = _fitMode = null;
        State.Zoom = value;
    }

    private void FitCanvas(string mode)
    {
        _drawer = null;
        _fitMode = _pendingFit = mode;
    }

    [JSInvokable]
    public Task WorkspaceResized(int width, int height, bool coarse) => InvokeAsync(() =>
    {
        var phone = width < 600 || (width < 1024 && height < 480);
        if (_compact != (width < 1024) || phone != _phone)
        {
            _drawer = _panel = null;
            _documentsOpen = _moreOpen = false;
            _pan = false;
        }
        _compact = width < 1024;
        _phone = phone;
        _shortScreen = height < 480 && width >= 600;
        _coarse = coarse;
        _pendingFit = _fitMode;
        StateHasChanged();
    });

    private async Task UpdateFitAsync()
    {
        if (_pendingFit is not { } mode || State.IsPreviewing || ShowCode) return;
        _pendingFit = null;
        var zoom = await Js.InvokeAsync<double>("omniDesigner.measureFit", _rootRef, mode);
        if (zoom > 0 && mode == _fitMode && Math.Abs(State.Zoom - zoom) > 0.00005)
        {
            State.Zoom = zoom;
            StateHasChanged();
        }
    }

    private async Task ToggleFullScreenAsync()
    {
        if (!await Js.InvokeAsync<bool>("omniDesigner.toggleFullScreen", _rootRef))
        {
            _maximized = !_maximized;
        }
    }

    private readonly string _fontRules = string.Concat(
        Reporting.Fonts.ReportFonts.Current?.Faces.Select(Reporting.Fonts.ReportFontCss.Rule) ?? []);

    private LeftPanel? _leftPanel;

    private async Task OnToggleTheme()
    {
        State.ToggleTheme();
        try { await Js.InvokeVoidAsync("omniDesigner.setTheme", State.Theme, _rootRef); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }
}
