using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

public partial class TablixSurface
{
    private ElementReference _actions;
    private int _fieldRevision;

    private TablixCell? Current => Grid.Focus is { } area
        ? Grid.Cells.FirstOrDefault(c => CellRange.Of(c) == area) : null;

    private async Task OpenActions(TablixCell? cell = null, MouseEventArgs? args = null)
    {
        CancelEdit();
        if (cell is not null && !Grid.Contains(cell)) Grid.Select(cell);
        if (Grid.Focus is null) return;
        Grid.Changed?.Invoke();
        StateHasChanged();
        await Js.InvokeVoidAsync("omniDesigner.openCellActions", _actions, ActiveId,
            args?.ClientX, args?.ClientY);
    }

    private async Task RunAction(Action execute)
    {
        await Js.InvokeVoidAsync("omniDesigner.closeCellActions", _actions);
        execute();
        _restoreFocus = !_focusInput && !_focusChoice;
        Grid.Changed?.Invoke();
    }

    private void DropField(ChangeEventArgs args)
    {
        if (args.Value is string value && value.Split('|', 2) is [var target, var field])
        {
            Assign(target, field);
        }
    }

    private void Assign(string target, string field)
    {
        _fieldRevision++;
        CancelEdit();
        Grid.Assign(History, target, field);
        _restoreFocus = _reveal = true;
    }
}
