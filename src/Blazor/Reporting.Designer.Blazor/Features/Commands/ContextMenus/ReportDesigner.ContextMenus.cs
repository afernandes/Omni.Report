using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // Context menu state — populated by OnContextMenuRequest JS interop.
    private bool _ctxVisible;
    private double _ctxX;
    private double _ctxY;
    private IReadOnlyList<ContextMenu.ContextMenuItem> _ctxItems = Array.Empty<ContextMenu.ContextMenuItem>();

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
            CommandItem("arrange.group"), CommandItem("arrange.ungroup"), CommandItem("arrange.enter"),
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
                    var el = State.EditableItems.FirstOrDefault(e => e.Id == id);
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
}
