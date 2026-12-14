using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Selection;

/// <summary>Plans a complete selection edit before applying it to the current history.</summary>
internal sealed class SelectionLayout(
    IReadOnlyList<ElementViewModel> selection, ReportDefinitionViewModel? report, CommandHistory? history)
{
    public static bool HasBoundGeometry(ElementViewModel item) => SelectionEdit.IsBound(item, "Bounds");

    public static bool CanChange(IReadOnlyList<ElementViewModel> items) =>
        items.Count > 0 && !items.Any(item => SelectionCommands.IsProtected(item) || HasBoundGeometry(item));

    public void Align(Arrange.Op operation, string description, bool useGroupBounds = false)
    {
        var minimum = operation is Arrange.Op.DistributeH or Arrange.Op.DistributeV ? 3 : 2;
        if (selection.Count < minimum || !CanChange(selection)) return;
        var positions = SelectionGeometry.Positions(operation, selection.Select(item => item.Bounds).ToArray(), useGroupBounds);
        var changes = new List<IDesignerCommand>();
        for (var i = 0; i < selection.Count; i++)
        {
            var item = selection[i];
            var (x, y) = positions[i];
            if (BandDesignArea.For(report, item) is { } area)
            {
                x = area.FitX(x, item.Width);
                y = area.FitY(y, item.Height);
            }
            Move(changes, item, x, y);
        }
        Apply(description, changes);
    }

    public void MatchSize(bool width, bool height, string description)
    {
        if (selection.Count < 2 || !CanChange(selection)) return;
        var reference = selection[0].Bounds;
        var changes = new List<IDesignerCommand>();
        foreach (var item in selection)
        {
            var target = SelectionGeometry.MatchSize(item.Bounds, reference, width, height);
            var area = BandDesignArea.For(report, item);
            var w = area?.FitWidth(item.X, target.Width) ?? target.Width;
            var h = area?.FitHeight(item.Y, target.Height) ?? target.Height;
            if (w != item.Width || h != item.Height) changes.Add(new ResizeElementCommand(item, w, h));
        }
        Apply(description, changes);
    }

    public void Center(bool horizontal)
    {
        if (report is null || !CanChange(selection)) return;
        var changes = new List<IDesignerCommand>();
        foreach (var item in selection)
        {
            var root = item;
            while (root.ParentElement is { } parent) root = parent;
            var band = report.Bands.FirstOrDefault(candidate => candidate.Elements.Contains(root));
            if (band is null) return;
            var area = BandDesignArea.For(report, item);
            var width = item.ParentElement?.Width ?? area?.Width ?? report.PageSetup.ContentWidth;
            var height = item.ParentElement?.Height ?? area?.Height ?? band.Height;
            var x = horizontal ? SelectionGeometry.Center(width, item.Width) : item.X;
            var y = horizontal ? item.Y : SelectionGeometry.Center(height, item.Height);
            Move(changes, item, x, y);
        }
        Apply("Center selection", changes);
    }

    public void Nudge(bool horizontal, double deltaMm)
    {
        if (report is null || !CanChange(selection)) return;
        var changes = new List<IDesignerCommand>();
        foreach (var item in selection)
        {
            var band = report.Bands.FirstOrDefault(candidate => candidate.Elements.Contains(item));
            if (band is null) continue;
            var area = BandDesignArea.For(report, item);
            var x = horizontal
                ? SelectionGeometry.Offset(item.X, item.Width, area?.Width ?? report.PageSetup.ContentWidth, deltaMm)
                : item.X;
            var y = horizontal
                ? item.Y
                : SelectionGeometry.Offset(item.Y, item.Height, area?.Height ?? band.Height, deltaMm);
            changes.Add(new MoveElementCommand(item, x, y));
        }
        Apply("Move selection", changes);
    }

    private static void Move(List<IDesignerCommand> changes, ElementViewModel item, Unit x, Unit y)
    {
        if (item.X != x || item.Y != y) changes.Add(new MoveElementCommand(item, x, y));
    }

    private void Apply(string description, List<IDesignerCommand> changes)
    {
        if (changes.Count == 0) return;
        var command = new CompositeCommand(description, changes);
        if (history is null) command.Execute();
        else history.Push(command);
    }
}
