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
            if (_drawer is not null) { _drawer = null; _focusRootPending = true; return; }
            if (State.IsPreviewing) { ClosePreview(); return; }
            State.SelectedElement = null;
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

        // Arrow keys move EVERY selected element by the same step. Shift = 10mm coarse,
        // bare = 1mm fine. Matches Visual Studio / DevExpress / Telerik.
        if (!State.IsPreviewing && State.SelectedElements.Count > 0
            && (e.Key == "ArrowLeft" || e.Key == "ArrowRight" || e.Key == "ArrowUp" || e.Key == "ArrowDown"))
        {
            if (!_selection.CanEdit || State.SelectedElements.Any(item => Features.Formatting.SelectionEdit.IsBound(item, "Bounds"))) return;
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
}
