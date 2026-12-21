using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Groups;

internal static class GroupEdit
{
    public static IEnumerable<ElementViewModel> Path(ElementViewModel? item)
    {
        var stack = new Stack<ElementViewModel>();
        for (; item is not null; item = item.ParentElement) stack.Push(item);
        return stack;
    }

    public static BandViewModel? Band(ReportDefinitionViewModel report, ElementViewModel item)
    {
        while (item.ParentElement is { } parent) item = parent;
        return report.Bands.FirstOrDefault(b => b.Elements.Contains(item));
    }

    public static ContainerTransform Frame(ElementViewModel item)
    {
        var frame = new ContainerTransform(item.Bounds, item.Content.Angle);
        return item.ParentElement is { } parent ? Frame(parent).Compose(frame) : frame;
    }

    public static bool CanEnter(ElementViewModel? item) =>
        item is { Kind: DesignerElementKind.Rectangle, CellOwner: null } &&
        item.Width > Unit.Zero && item.Height > Unit.Zero && !SelectionCommands.IsProtected(item) &&
        QuarterTurn.IsSupported(item.Content.Angle);

    public static bool HasLock(ElementViewModel item) => item.IsLocked || item.Children.Any(HasLock);
}
