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
        bindings.BindSelection(State, _selection, FlushCodeAsync);
        bindings.BindToolbox(OnInsert);
        BindFileCommands(bindings);
        BindViewCommands(bindings);
        BindEditingCommands(bindings);

        return new DesignerCommandService(State,
            DesignerCommandCatalog.Build(_output.Exporters, key => T(key), _documents.HasLibrary),
            Services.GetServices<IDesignerAction>(), key => T(key), bindings, () => _output.IsBusy,
            id => _alert = new("Unknown command", T("The command '{0}' is unavailable in this designer.", id)));
    }

    private void BindFileCommands(DesignerCommandBindings bindings)
    {
        bindings.BindAsync("file.new", _documents.BeginCreationAsync);
        bindings.BindAsync("file.open", OpenFilePickerAsync);
        bindings.BindAsync("file.save", () => SaveDocumentAsync(false));
        bindings.Bind("file.saveas", _documents.BeginSaveAs);
        bindings.BindAsync("file.library", OpenLibraryAsync);
        bindings.BindAsync("file.copy", () => DownloadCopyAsync(Features.Output.OutputFileName.Sanitize(State.Report.Name) + ".repx"));
        bindings.BindAsync("file.repjson", () => DownloadCopyAsync(State.Report.Name + ".repjson"));
        bindings.BindAsync("file.export.rdl", OnExportRdl);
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
        bindings.BindAsync("edit.expression", () => OpenExpressionEditor());
        bindings.Bind("edit.visibility", () => ToggleSelectedProperty(false));
        bindings.Bind("edit.lock", () => ToggleSelectedProperty(true));
        bindings.BindAsync("report.parameters", async () =>
        {
            if (_compact) _drawer = "left";
            else if (_preferences.LeftCollapsed || _maximized) await TogglePanelAsync("left");
            _leftPanel?.ShowParameters();
        });
        bindings.Bind("report.colors", () => _replaceColorsOpen = true);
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
}
