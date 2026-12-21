using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Features.Selection;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Groups;

internal static class GroupCommands
{
    public static string? Check(DesignerState state, bool split)
    {
        var items = state.SelectedElements;
        if (items.Count == 0 || GroupEdit.Band(state.Report, items[0]) is not { } band)
            return "Select a component first.";
        if (items.Any(item => SelectionCommands.IsProtected(item) || GroupEdit.HasLock(item)))
            return "Unlock the selection to edit it.";
        if (items.Any(SelectionLayout.HasBoundGeometry)) return "Edit the expression first";
        if (!split)
        {
            if (items.Count < 2) return "Select at least two components.";
            if (items.Max(i => i.Bounds.Right) <= items.Min(i => i.X) ||
                items.Max(i => i.Bounds.Bottom) <= items.Min(i => i.Y))
            {
                return "The group must have a positive width and height.";
            }
            return items.All(item => item.ParentElement == items[0].ParentElement &&
                GroupEdit.Band(state.Report, item) == band && item.CellOwner is null)
                ? null : "Select components in the same container.";
        }
        var frame = items[0];
        if (items.Count != 1 || !GroupEdit.CanEnter(frame) || frame.Children.Count == 0)
            return "Select one group.";
        if (frame.ToElement().PropertyExpressions.Count > 0 || frame.Children.Any(SelectionLayout.HasBoundGeometry))
            return "Edit the expression first";
        if (frame.HasAction || !string.IsNullOrEmpty(frame.Bookmark) || !frame.IsVisible || frame.FillColor is not null || frame.BackgroundColor is not null ||
            frame.Border is not null || frame.CornerRadiusMm != 0 || frame.ConditionalFormats.Count > 0 ||
            frame.Children.Any(child => !BandDesignArea.Local(frame).Contains(child.Bounds) ||
                !CanTurn(child, frame.Content.Angle)))
        {
            return "Ungrouping would change the appearance of this group.";
        }
        return null;
    }

    private static bool CanTurn(ElementViewModel item, double angle) =>
        angle == 0 || (item.Kind != DesignerElementKind.External &&
            item.ToElement() is IRotationTarget target && !SelectionEdit.IsBound(item, "Angle") &&
            RotationSelection.Accepts(target, (target.Angle + angle) % 360));

    public static IDesignerCommand? Transfer(ReportDefinitionViewModel report, ElementViewModel item,
        BandViewModel destination, ElementViewModel? parent, int index, Rectangle? proposed = null)
    {
        if (SelectionCommands.IsProtected(item) || GroupEdit.HasLock(item) ||
            !report.Bands.Contains(destination) || GroupEdit.Band(report, item) is not { } source ||
            GroupEdit.Path(parent).Contains(item) || index < 0 ||
            (parent is not null && (!GroupEdit.CanEnter(parent) || GroupEdit.Band(report, parent) != destination)))
        {
            return null;
        }
        if (item.ParentElement is null && parent is null)
            return TransferElementCommand.Create(report, item, destination, index);

        var bounds = proposed ?? item.Bounds;
        var angle = item.Content.Angle;
        if (item.ParentElement != parent)
        {
            if (SelectionLayout.HasBoundGeometry(item)) return null;
            var oldFrame = item.ParentElement is null ? default : GroupEdit.Frame(item.ParentElement);
            var newFrame = parent is null ? default : GroupEdit.Frame(parent);
            var turn = (oldFrame.Angle - newFrame.Angle + 360) % 360;
            if (!CanTurn(item, turn)) return null;
            angle = (angle + turn) % 360;
            var physical = oldFrame.Project(bounds);
            var a = newFrame.Inverse(physical.Location);
            var b = newFrame.Inverse(new Point(physical.Right, physical.Bottom));
            var local = new Rectangle(a.X < b.X ? a.X : b.X, a.Y < b.Y ? a.Y : b.Y,
                new Unit(Math.Abs(a.X.Mils - b.X.Mils)), new Unit(Math.Abs(a.Y.Mils - b.Y.Mils)));
            var area = parent is not null ? BandDesignArea.Local(parent) :
                BandDesignArea.For(report.PageSetup, destination) ?? new(report.PageSetup.ContentWidth, destination.Height);
            if (local.Width > area.Width || local.Height > area.Height) return null;
            bounds = area.Fit(local);
        }
        return new CompositeCommand("Move component", [
            new RemoveElementCommand(source, item),
            new PlaceElementCommand(destination, parent, item, index, bounds, angle)
        ]);
    }

    public static void Apply(DesignerState state, bool split)
    {
        if (Check(state, split) is not null) return;
        var first = state.SelectedElements[0];
        var band = GroupEdit.Band(state.Report, first)!;
        var parent = first.ParentElement;
        var siblings = parent?.Children ?? band.Elements;
        var commands = new List<IDesignerCommand>();
        if (split)
        {
            var children = first.Children.ToArray();
            int index = siblings.IndexOf(first);
            var frame = new ContainerTransform(first.Bounds, first.Content.Angle);
            commands.Add(new RemoveElementCommand(band, first));
            foreach (var child in children)
            {
                commands.Add(new RemoveElementCommand(band, child));
                commands.Add(new PlaceElementCommand(band, parent, child, index++, frame.Project(child.Bounds),
                    (child.Content.Angle + frame.Angle) % 360));
            }
            state.History.Push(new CompositeCommand("Ungroup", commands));
            state.SelectMany(children);
            return;
        }

        var items = siblings.Where(state.SelectedElements.Contains).ToArray();
        int position = siblings.IndexOf(items[0]);
        var x = items.Min(i => i.X);
        var y = items.Min(i => i.Y);
        var bounds = new Rectangle(x, y, items.Max(i => i.Bounds.Right) - x, items.Max(i => i.Bounds.Bottom) - y);
        var group = new ElementViewModel(DesignerElementKind.Rectangle, Guid.NewGuid().ToString("n"));
        foreach (var item in items) commands.Add(new RemoveElementCommand(band, item));
        commands.Add(new PlaceElementCommand(band, parent, group, position, bounds, 0));
        foreach (var item in items)
        {
            var local = item.Bounds with { X = item.X - x, Y = item.Y - y };
            commands.Add(new PlaceElementCommand(band, group, item, int.MaxValue, local, item.Content.Angle));
        }
        state.History.Push(new CompositeCommand("Group", commands));
        state.SelectedElement = group;
    }
}
