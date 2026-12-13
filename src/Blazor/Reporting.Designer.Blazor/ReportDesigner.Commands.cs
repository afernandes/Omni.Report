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
    private DesignerCommandService _commandService = default!;
    private Task OnMenuCommand(string id) => _commandService.ExecuteAsync(id);

    private async Task RunCommandAsync(string id)
    {
        switch (id)
        {
            case "file.new": await OnNewTab(); break;
            case "file.save": await OnSave(); break;
            case "file.saveas": StartSaveAs(); break;
            case "file.library": await OpenLibraryAsync(); break;
            case "file.copy":
                if (await FlushCodeAsync()) await Js.InvokeVoidAsync("omniViewer.download", SafeFileName(State.Report.Name) + ".repx", "application/xml", new Reporting.Serialization.RepxSerializer(migrations: null, components: State.Components).SaveToBytes(State.BuildDefinition()));
                break;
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
            case "edit.component": await EditSelectionAsync(); break;
            case "edit.expression": await OpenExpressionEditor(); break;
            case "edit.visibility": ToggleSelectedProperty(false); break;
            case "edit.lock": ToggleSelectedProperty(true); break;
            case "arrange.band.horizontal": CenterInBandH(); break;
            case "arrange.band.vertical": CenterInBandV(); break;
            case "edit.undo": await OnUndo(); break;
            case "edit.redo": await OnRedo(); break;
            case "edit.cut": OnCut(); break;
            case "edit.copy": OnCopy(); break;
            case "edit.paste": OnPaste(); break;
            case "edit.delete": OnDeleteSelected(); break;
            case "edit.duplicate": DuplicateSelected(); break;
            case "edit.selectall": SelectAllInActiveBand(); break;
            case "view.grid": await ApplyWorkspaceAsync(_preferences with { ShowGrid = !State.GridVisible }); break;
            case "view.snap": await ApplyWorkspaceAsync(_preferences with { Snap = !State.SnapToGrid }); break;
            case "view.rulers":
                if (_phone) _mobileRulers = !_mobileRulers;
                else await ApplyWorkspaceAsync(_preferences with { ShowRulers = !State.RulersVisible });
                break;
            case "view.theme": await OnToggleTheme(); break;
            case "view.zoomin": SetZoom(State.Zoom + 0.1); break;
            case "view.zoomout": SetZoom(State.Zoom - 0.1); break;
            case "view.zoom100": SetZoom(1); break;
            case "view.fitwidth": FitCanvas("width"); break;
            case "view.fitpage": FitCanvas("page"); break;
            case "view.fitselection": FitCanvas("selection"); break;
            case "view.problems": await ToggleProblemsAsync(); break;
            case "view.workspace": _workspaceDialog = true; break;
            case "view.maximize": _maximized = !_maximized; _drawer = null; break;
            case "view.fullscreen": await ToggleFullScreenAsync(); break;
            case "view.reset": await ResetWorkspaceAsync(); break;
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
            case "report.parameters":
                if (_compact) _drawer = "left";
                else if (_preferences.LeftCollapsed || _maximized) await TogglePanelAsync("left");
                _leftPanel?.ShowParameters();
                break;
            case "report.colors": _replaceColorsOpen = true; break;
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
