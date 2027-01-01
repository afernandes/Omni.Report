using Reporting.Designer.Blazor.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private DesignerCommandService _commandService = default!;

    private Task OnMenuCommand(string id) => _commandService.ExecuteAsync(id);
    private Task InsertAsync(DesignerElementKind kind) => OnMenuCommand(DesignerCommandCatalog.InsertId(kind));

    private Task ZoomFromToolbarAsync(double value) => value == State.Zoom
        ? Task.CompletedTask
        : OnMenuCommand(value > State.Zoom ? "view.zoomin" : "view.zoomout");

    private DesignerCommandService CreateCommandService()
    {
        var bindings = new DesignerCommandBindings();
        bindings.BindSelection(State, _selection, FlushCodeAsync, () =>
        {
            if (ActiveGrid is not { Focus: not null } grid) return false;
            grid.ReplaceText(State.History, "");
            return true;
        });
        bindings.BindToolbox(OnInsert);
        BindFileCommands(bindings);
        BindViewCommands(bindings);
        BindEditingCommands(bindings);

        return new DesignerCommandService(State,
            DesignerCommandCatalog.Build(_output.Exporters, key => T(key), _documents.HasLibrary, State.RdlAdapter is not null),
            Services.GetServices<IDesignerAction>(), key => T(key), bindings, () => _output.IsBusy,
            id => _alert = new("Unknown command", T("The command '{0}' is unavailable in this designer.", id)))
        {
            HasCellSelection = () => ActiveGrid?.Focus is not null
        };
    }

    private void BindFileCommands(DesignerCommandBindings bindings)
    {
        bindings.BindAsync("file.new", _documents.BeginCreationAsync);
        bindings.BindAsync("file.open", OpenFilePickerAsync);
        bindings.BindAsync("file.save", () => SaveDocumentAsync(false));
        bindings.Bind("file.saveas", _documents.BeginSaveAs);
        bindings.BindAsync("file.library", OpenLibraryAsync);
        bindings.BindAsync("file.copy", () => DownloadCopyAsync(Features.Output.OutputFileName.Sanitize(State.Report.Name) + ".omnireport"));
        bindings.BindAsync("file.repjson", () => DownloadCopyAsync(Features.Output.OutputFileName.Sanitize(State.Report.Name) + ".omnireport.json"));
        if (State.RdlAdapter is not null) bindings.BindAsync("file.export.rdl", OnExportRdl);
        foreach (var descriptor in _output.Exporters)
        {
            if (descriptor.Format != "rdl")
                bindings.BindAsync("file.export." + descriptor.Format, () => ExportAsync(descriptor, refresh: true));
        }

        bindings.BindAsync("file.print", () => _output.RequestPrintAsync(refresh: true));
    }

    private async Task OpenFilePickerAsync()
    {
        try { await Js.InvokeVoidAsync("omniDesigner.openFile", _rootRef); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }

    private void BindViewCommands(DesignerCommandBindings bindings)
    {
        bindings.Bind("view.form", () => State.FormVisible = !State.FormVisible);
        bindings.BindAsync("view.grid", () => ApplyWorkspaceAsync(_preferences with { ShowGrid = !State.GridVisible }));
        bindings.BindAsync("view.snap", () => ApplyWorkspaceAsync(_preferences with { Snap = !State.SnapToGrid }));
        bindings.BindAsync("view.rulers", async () =>
        {
            if (_phone) _mobileRulers = !_mobileRulers;
            else await ApplyWorkspaceAsync(_preferences with { ShowRulers = !State.RulersVisible });
        });
        bindings.BindAsync("view.theme", OnToggleTheme);
        bindings.Bind("view.zoomin", () => SetZoom(State.Zoom + 0.1));
        bindings.Bind("view.zoomout", () => SetZoom(State.Zoom - 0.1));
        bindings.Bind("view.zoom100", () => SetZoom(1));
        bindings.Bind("view.fitwidth", () => FitCanvas("width"));
        bindings.Bind("view.fitpage", () => FitCanvas("page"));
        bindings.Bind("view.fitselection", () => FitCanvas("selection"));
        bindings.BindAsync("view.problems", ToggleProblemsAsync);
        bindings.Bind("view.workspace", () => _workspaceDialog = true);
        bindings.Bind("view.maximize", () =>
        {
            _maximized = !_maximized;
            _drawer = null;
        });
        bindings.BindAsync("view.fullscreen", ToggleFullScreenAsync);
        bindings.BindAsync("view.reset", ResetWorkspaceAsync);
        bindings.BindAsync("view.preview", OnPreview);
    }

    private void BindEditingCommands(DesignerCommandBindings bindings)
    {
        bindings.BindAsync("edit.component", EditSelectionAsync);
        bindings.BindAsync("edit.expression", () =>
        {
            if (ActiveGrid is { Focus: not null } grid &&
                (grid.Targets.Count != 1 || grid.Targets[0].Kind is not (DesignerElementKind.Label or DesignerElementKind.TextBox)))
            {
                return Task.CompletedTask;
            }
            return OpenExpressionEditor();
        });
        bindings.Bind("edit.visibility", _selection.ToggleVisibility);
        bindings.Bind("edit.lock", _selection.ToggleLock);
        bindings.BindAsync("report.parameters", async () =>
        {
            if (_compact) _drawer = "left";
            else if (_preferences.LeftCollapsed || _maximized) await TogglePanelAsync("left");
            _leftPanel?.ShowParameters();
        });
        bindings.Bind("report.themes", () => _themesOpen = true);
        bindings.Bind("report.styles", OpenStyleManager);
        bindings.Bind("report.colors", () => _replaceColorsOpen = true);
        bindings.Bind("report.globalization", () => OpenTranslations(null));
        bindings.Bind("report.pagesetup", OnOpenPageSetup);
        bindings.Bind("report.code", OpenScripts);
        bindings.Bind("report.validate", ValidateExpressions);
        bindings.Bind("help.shortcuts", () => _shortcutsOpen = true);
        bindings.Bind("help.about", () => _aboutOpen = true);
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
            if (_compact) _drawer = "right";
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

    private readonly Services.DesignerMenuCoordinator _menus = new();
    private Features.Commands.SelectionCommands _selection = default!;

    private bool _shortcutsOpen;

    // Menus, palette and shortcuts dialog render this one list (see DesignerCommandCatalog).
    private IReadOnlyList<Reporting.Designer.Blazor.Services.DesignerCommand> _commands = [];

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
}
