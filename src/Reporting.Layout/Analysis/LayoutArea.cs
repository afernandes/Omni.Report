using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Layout.Analysis;

/// <summary>A null dimension is unresolved or unbounded. Coordinates are relative to the immediate parent.</summary>
internal readonly record struct LayoutArea(Unit? Width, Unit? Height)
{
    public static LayoutArea ForChildren(ReportElement parent)
    {
        var angle = parent is RectangleElement rectangle ? rectangle.Angle : 0;
        if (parent.PropertyExpressions.ContainsKey("Angle") || !QuarterTurn.IsSupported(angle))
        {
            return default;
        }

        var local = new ContainerTransform(parent.Bounds, angle).LocalBounds;
        bool swap = angle is 90 or 270;
        return new(
            Bound(parent, swap ? "Height" : "Width") ? null : local.Width,
            Bound(parent, swap ? "Width" : "Height") ? null : local.Height);
    }

    public static bool Bound(ReportElement element, string dimension) =>
        element.PropertyExpressions.Count != 0 &&
        (element.PropertyExpressions.ContainsKey("Bounds") || element.PropertyExpressions.ContainsKey("Bounds." + dimension));

    public string? Overflow(ReportElement item)
    {
        var bounds = item.Bounds;
        bool x = !Bound(item, "X");
        bool y = !Bound(item, "Y");
        if (x && bounds.X < Unit.Zero) return "Bounds.X";
        if (y && bounds.Y < Unit.Zero) return "Bounds.Y";
        if (Width is { } width && x && !Bound(item, "Width") && bounds.Right > width)
        {
            return bounds.Width > width ? "Bounds.Width" : "Bounds.X";
        }
        if (Height is { } height && y && !Bound(item, "Height") && bounds.Bottom > height &&
            item is not TextBoxElement { CanShrink: true } && !item.PropertyExpressions.ContainsKey("CanShrink"))
        {
            return bounds.Height > height ? "Bounds.Height" : "Bounds.Y";
        }
        return null;
    }
}
