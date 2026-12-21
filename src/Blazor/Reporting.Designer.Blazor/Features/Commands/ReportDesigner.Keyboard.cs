using Microsoft.AspNetCore.Components.Web;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // ─── Keyboard ───────────────────────────────────────────────────────────────
    private async Task OnKeyDown(KeyboardEventArgs e)
    {
        if (State.CommandPaletteOpen || _focusScope.HasOpenModal)
        {
            return; // the palette and the dialogs handle their own keys; nothing may change the report behind them
        }
        // Designer-wide shortcuts: they work from anywhere, a text field included.
        if (e.Key == "F5") { await OnMenuCommand("view.preview"); return; }
        if (ShowCode && !(e.CtrlKey || e.MetaKey)) return;
        if (e.Key == "F8") { await OnMenuCommand("edit.expression"); return; }
        if (e.CtrlKey || e.MetaKey)
        {
            switch (e.Key.ToLowerInvariant())
            {
                case "s": await OnMenuCommand(e.ShiftKey ? "file.saveas" : "file.save"); return;
                case "k": OnOpenPalette(); return;
                case "p": await OnMenuCommand("file.print"); return;
                case "l" when e.ShiftKey: await OnMenuCommand("view.theme"); return;
                case "/": await OnMenuCommand("help.shortcuts"); return;
                case "o": await OnMenuCommand("file.open"); return;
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
            if (_drawer is not null) { _drawer = null; _focusRootPending = true; return; }
            if (State.IsPreviewing || _preview.IsPreparing) { ClosePreview(); return; }
            if (ActiveGrid is { } grid && (grid.Focus is not null || grid.Expanded))
            {
                grid.Clear();
                grid.Expanded = false;
                return;
            }
            if (State.EditingGroup is not null) { State.LeaveGroup(); return; }
            State.SelectedElement = null;
            return;
        }
        if (!State.IsPreviewing && e.Key == "Enter" && State.SelectedElements.Count == 1 &&
            Features.Groups.GroupEdit.CanEnter(State.SelectedElement))
        {
            State.EnterGroup(State.SelectedElement);
            return;
        }
        if (!State.IsPreviewing && e.Key == "F2" && !e.AltKey && !e.CtrlKey && !e.MetaKey && !e.ShiftKey)
        {
            await OnMenuCommand("edit.component");
            return;
        }
        if (e.Key is "Delete" or "Backspace")
        {
            await OnMenuCommand("edit.delete");
            return;
        }

        var shortcut = (e.CtrlKey || e.MetaKey ? "Ctrl+" : "") + (e.AltKey ? "Alt+" : "")
            + (e.ShiftKey ? "Shift+" : "") + e.Key;
        if (_commandService.FindShortcut(shortcut) is { } command)
        {
            await OnMenuCommand(command);
            return;
        }

        if (State.IsPreviewing) return;
        if (ActiveGrid?.Focus is not null) return;
        var step = e.ShiftKey ? 10.0 : 1.0;
        switch (e.Key)
        {
            case "ArrowLeft": _selection.Layout.Nudge(horizontal: true, -step); break;
            case "ArrowRight": _selection.Layout.Nudge(horizontal: true, step); break;
            case "ArrowUp": _selection.Layout.Nudge(horizontal: false, -step); break;
            case "ArrowDown": _selection.Layout.Nudge(horizontal: false, step); break;
        }
    }
}
