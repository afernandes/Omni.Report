using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Commands;

/// <summary>One selection operation per undo entry, regardless of the initiating surface.</summary>
internal sealed class SelectionCommands(DesignerState state)
{
    public static bool IsProtected(ElementViewModel? item)
    {
        for (; item is not null; item = item.ParentElement)
        {
            if (item.IsLocked) return true;
        }
        return false;
    }

    public bool CanEdit => state.SelectedElements.Count > 0 && !state.SelectedElements.Any(IsProtected);

    private BandViewModel? Owner(ElementViewModel item)
    {
        while (item.ParentElement is { } parent) item = parent;
        return state.Report.Bands.FirstOrDefault(b => b.Elements.Contains(item));
    }

    public void Delete(bool cut = false)
    {
        if (!CanEdit) return;
        var targets = state.SelectedElements.ToHashSet();
        var removals = new List<IDesignerCommand>();
        foreach (var item in targets)
        {
            if (Owner(item) is not { } band) return;
            if (HasSelectedAncestor(item, targets)) continue;
            removals.Add(new RemoveElementCommand(band, item));
        }
        if (removals.Count == 0) return;
        var copies = cut ? CopySelection() : null;
        state.History.Push(new CompositeCommand(cut ? "Cut selection" : "Delete selection", removals));
        if (copies is not null) state.Clipboard = copies;
        state.ClearSelection();
    }

    private static bool HasSelectedAncestor(ElementViewModel item, HashSet<ElementViewModel> selected)
    {
        for (var parent = item.ParentElement; parent is not null; parent = parent.ParentElement)
        {
            if (selected.Contains(parent)) return true;
        }
        return false;
    }

    private List<ElementViewModel> CopySelection()
    {
        var selected = state.SelectedElements.ToHashSet();
        return state.SelectedElements.Where(e => !HasSelectedAncestor(e, selected)).Select(e => e.Clone()).ToList();
    }

    public void Copy()
    {
        if (state.SelectedElements.Count > 0) state.Clipboard = CopySelection();
    }

    public void Paste(bool duplicate = false)
    {
        if (duplicate && !CanEdit) return;
        var sources = duplicate ? state.SelectedElements : state.Clipboard;
        if (sources.Count == 0) return;
        var destination = state.ActiveBand
            ?? (state.SelectedElement is { } selected ? Owner(selected) : null)
            ?? state.Report.FindBand(DesignerBandKind.Detail)
            ?? state.Report.Bands.FirstOrDefault();
        var additions = new List<(BandViewModel Band, ElementViewModel Item)>();
        var targets = sources.ToHashSet();
        foreach (var source in sources)
        {
            if (duplicate && HasSelectedAncestor(source, targets)) continue;
            var band = duplicate ? Owner(source) : destination;
            if (band is null || !state.Report.Bands.Contains(band)) return;
            var item = source.Clone();
            item.X += Unit.FromMm(2);
            item.Y += Unit.FromMm(2);
            additions.Add((band, item));
        }
        var commands = new List<IDesignerCommand>();
        foreach (var group in additions.GroupBy(entry => entry.Band))
        {
            var band = group.Key;
            var area = BandDesignArea.For(state.Report.PageSetup, band);
            var height = Math.Max(band.Height.ToMm(), group.Max(entry => entry.Item.Height.ToMm()));
            if (area is null && height > band.Height.ToMm())
            {
                commands.Add(new ChangePropertyCommand<Unit>("Grow band", () => band.Height,
                    value => band.Height = value, Unit.FromMm(height)));
            }
            foreach (var (_, item) in group)
            {
                if (area is not null)
                {
                    item.Bounds = area.Fit(item.Bounds);
                }
                else
                {
                    item.Y = Unit.FromMm(Math.Clamp(item.Y.ToMm(), 0, height - item.Height.ToMm()));
                }
                commands.Add(new AddElementCommand(band, item));
            }
        }
        if (commands.Count == 0) return;
        state.History.Push(new CompositeCommand(duplicate ? "Duplicate selection" : "Paste selection", commands));
        state.SelectMany(additions.Select(entry => entry.Item));
    }

    public void Order(int direction, bool toEdge = false)
    {
        if (!CanEdit || direction is not (1 or -1)) return;
        var selected = state.SelectedElements.ToHashSet();
        var commands = new List<IDesignerCommand>();
        var owners = selected.Select(item => item.ParentElement?.Children ?? Owner(item)?.Elements).Distinct();
        foreach (var list in owners)
        {
            if (list is null) continue;
            var order = list.ToList();
            if (toEdge)
            {
                order = order.OrderBy(item => selected.Contains(item) ? direction : 0).ToList();
            }
            else
            {
                var forward = direction > 0;
                for (int i = forward ? order.Count - 2 : 1; i >= 0 && i < order.Count; i -= direction)
                {
                    if (!selected.Contains(order[i]) || selected.Contains(order[i + direction])) continue;
                    (order[i], order[i + direction]) = (order[i + direction], order[i]);
                }
            }
            if (list.SequenceEqual(order)) continue;
            commands.Add(new ChangePropertyCommand<ElementViewModel[]>("Change order", list.ToArray, target =>
            {
                for (var index = 0; index < target.Length; index++)
                {
                    if (list[index] != target[index]) list.Move(list.IndexOf(target[index]), index);
                }
            }, order.ToArray()));
        }
        if (commands.Count != 0) state.History.Push(new CompositeCommand("Change order", commands));
    }

    public void Center(bool horizontal)
    {
        if (!CanEdit) return;
        var moves = new List<IDesignerCommand>();
        foreach (var item in state.SelectedElements)
        {
            if (Owner(item) is not { } band) return;
            var area = BandDesignArea.For(state.Report, item);
            var width = item.ParentElement?.Width ?? area?.Width ?? state.Report.PageSetup.ContentWidth;
            var height = item.ParentElement?.Height ?? area?.Height ?? band.Height;
            var x = horizontal ? Unit.FromMm(Math.Max(0, (width.ToMm() - item.Width.ToMm()) / 2)) : item.X;
            var y = horizontal ? item.Y : Unit.FromMm(Math.Max(0, (height.ToMm() - item.Height.ToMm()) / 2));
            if (item.X != x || item.Y != y) moves.Add(new MoveElementCommand(item, x, y));
        }
        if (moves.Count > 0) state.History.Push(new CompositeCommand("Center selection", moves));
    }
}
