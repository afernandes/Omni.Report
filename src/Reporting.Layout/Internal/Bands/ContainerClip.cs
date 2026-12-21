using Reporting.Common;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;

namespace Reporting.Layout.Internal;

internal static class ContainerClip
{
    public static LayoutPrimitive Apply(LayoutPrimitive item, Rectangle bounds, Unit radius)
    {
        if (item.ClipBounds is not { } inner)
            return item with { ClipBounds = bounds, ClipCornerRadius = radius };

        // Keep a tight rectangular envelope for search and the exact curved masks for playback.
        var clips = item.AdditionalClips;
        if (item.ClipCornerRadius != Unit.Zero || radius != Unit.Zero)
        {
            var masks = clips.ToList();
            if (item.ClipCornerRadius != Unit.Zero) masks.Add(new CanvasClip(inner, item.ClipCornerRadius));
            if (radius != Unit.Zero) masks.Add(new CanvasClip(bounds, radius));
            clips = new EquatableArray<CanvasClip>(masks);
        }
        return item with
        {
            ClipBounds = IntersectRect(inner, bounds),
            ClipCornerRadius = Unit.Zero,
            AdditionalClips = clips
        };
    }

    /// <summary>Axis-aligned intersection of two rectangles (empty when they don't overlap). Used to combine a
    /// nested container's clip with its parent's so the tighter bound wins.</summary>
    private static Rectangle IntersectRect(Rectangle a, Rectangle b)
    {
        var x = a.X > b.X ? a.X : b.X;
        var y = a.Y > b.Y ? a.Y : b.Y;
        var right = a.Right < b.Right ? a.Right : b.Right;
        var bottom = a.Bottom < b.Bottom ? a.Bottom : b.Bottom;
        return new Rectangle(x, y, right > x ? right - x : Unit.Zero, bottom > y ? bottom - y : Unit.Zero);
    }
}
