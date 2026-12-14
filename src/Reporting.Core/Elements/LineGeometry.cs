using Reporting.Geometry;

namespace Reporting.Elements;

/// <summary>Resolves the two endpoints against the current bounds, including layout overrides.</summary>
internal static class LineGeometry
{
    internal static (Point From, Point To) Endpoints(Rectangle bounds, LineDirection direction) =>
        direction switch
        {
            LineDirection.Horizontal =>
                (new Point(bounds.X, bounds.Y + bounds.Height / 2), new Point(bounds.Right, bounds.Y + bounds.Height / 2)),
            LineDirection.Vertical =>
                (new Point(bounds.X + bounds.Width / 2, bounds.Y), new Point(bounds.X + bounds.Width / 2, bounds.Bottom)),
            LineDirection.BottomLeftToTopRight =>
                (new Point(bounds.X, bounds.Bottom), new Point(bounds.Right, bounds.Y)),
            _ =>
                (new Point(bounds.X, bounds.Y), new Point(bounds.Right, bounds.Bottom)),
        };
}
