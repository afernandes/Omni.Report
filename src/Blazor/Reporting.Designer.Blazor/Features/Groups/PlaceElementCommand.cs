using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Groups;

/// <summary>Attaches a detached node without cloning it, preserving references held by older history entries.</summary>
internal sealed class PlaceElementCommand(BandViewModel band, ElementViewModel? parent,
    ElementViewModel item, int index, Rectangle bounds, double angle) : IDesignerCommand
{
    private readonly Rectangle _original = item.Bounds;
    private readonly double _angle = item.Content.Angle;
    public string Description => "Place component";

    public void Execute()
    {
        item.Bounds = bounds;
        item.Content.Angle = angle;
        if (parent is null)
        {
            band.AddElement(item);
            band.Elements.Move(band.Elements.Count - 1, Math.Min(index, band.Elements.Count - 1));
        }
        else
        {
            parent.AttachChild(item, index);
        }
    }

    public void Undo()
    {
        if (parent is null) band.RemoveElement(item);
        else parent.RemoveChild(item);
        item.Bounds = _original;
        item.Content.Angle = _angle;
    }
}
