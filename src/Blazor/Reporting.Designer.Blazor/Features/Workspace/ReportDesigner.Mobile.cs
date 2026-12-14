using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private bool _moreOpen;
    private bool _bandsHidden;
    private bool _sheetPending;

    private void ShowPanel(string panel)
    {
        var side = panel is "add" or "data" ? "left" : "right";
        if (_panel == panel && _drawer == side)
        {
            _drawer = _panel = null;
            return;
        }
        _panel = panel;
        _drawer = side;
        _sheetPending = true;
        switch (panel)
        {
            case "add": _leftPanel?.ShowToolbox(); break;
            case "data": _leftPanel?.ShowDataSources(); break;
            case "outline": _rightPanel?.ShowOutline(); break;
            default: _rightPanel?.ShowProperties(); break;
        }
    }

    private async Task SelectDocumentAsync(DocumentTab tab)
    {
        _documentsOpen = false;
        await OnActivateTab(tab);
    }

    private async Task CloseMobileDocumentAsync(DocumentTab tab)
    {
        _documentsOpen = false;
        await OnCloseTab(tab);
    }

    private async Task MobileActionAsync(string id)
    {
        _documentsOpen = _moreOpen = false;
        _drawer = null;
        if (id == "bands")
        {
            _bandsHidden = !_bandsHidden;
            _pendingFit = _fitMode;
        }
        else if (id == "issues")
        {
            await OnMenuCommand("view.problems");
        }
        else
        {
            await OnMenuCommand(id);
        }
    }

    private async Task MobileZoomChanged(ChangeEventArgs args)
    {
        var value = args.Value?.ToString();
        if (value is "width" or "page" or "selection") await OnMenuCommand("view.fit" + value);
        else if (value == "100") await OnMenuCommand("view.zoom100");
        else if (int.TryParse(value, out var percent)) SetZoom(percent / 100d);
    }

    private async Task RevealSheetSelectionAsync()
    {
        if (!_sheetPending || !_phone || _drawer is null) return;
        _sheetPending = false;
        await Js.InvokeVoidAsync("omniDesigner.revealAboveSheet", _rootRef);
    }
}
