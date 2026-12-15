using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal static class ShapeRenderer
{
    internal static DrawLinePrimitive EmitLine(LineElement line, Rectangle bounds)
    {
        var pen = new PenStyle(line.Pen.Color, line.Pen.Thickness, line.Pen.Style);
        var (from, to) = LineGeometry.Endpoints(bounds, line.Direction);
        return new DrawLinePrimitive
        {
            Bounds = bounds,
            From = from,
            To = to,
            Pen = pen,
            SourceElementId = line.Id,
        };
    }

    internal static bool IsUniform(Border? border)
        => border is not null && border.Top.IsVisible
           && border.Left == border.Top && border.Right == border.Top && border.Bottom == border.Top;

    // An ellipse has no sides; the first visible one stands for the outline, so a border set only on the bottom
    // still draws instead of being ignored because the top happened to be empty.
    internal static PenStyle? EllipsePen(Border? border)
        => border is null ? null
            : PenStyle.FromBorderSide(border.Top) ?? PenStyle.FromBorderSide(border.Right)
              ?? PenStyle.FromBorderSide(border.Bottom) ?? PenStyle.FromBorderSide(border.Left);

    /// <summary>Emits <paramref name="border"/> around <paramref name="bounds"/>: a single stroked rectangle when the
    /// four sides are identical, otherwise one line per visible side (top, right, bottom, left).</summary>
    internal static void EmitBorder(List<LayoutPrimitive> primitives, Border? border, Rectangle bounds, string elementId)
    {
        if (border is null)
        {
            return;
        }
        if (IsUniform(border))
        {
            primitives.Add(new DrawRectanglePrimitive
            {
                Bounds = bounds,
                SourceElementId = elementId,
                Pen = PenStyle.FromBorderSide(border.Top),
            });
            return;
        }
        Point topLeft = new(bounds.X, bounds.Y), topRight = new(bounds.Right, bounds.Y);
        Point bottomLeft = new(bounds.X, bounds.Bottom), bottomRight = new(bounds.Right, bounds.Bottom);
        AddSide(border.Top, topLeft, topRight);
        AddSide(border.Right, topRight, bottomRight);
        AddSide(border.Bottom, bottomLeft, bottomRight);
        AddSide(border.Left, topLeft, bottomLeft);

        void AddSide(BorderSide side, Point from, Point to)
        {
            if (PenStyle.FromBorderSide(side) is not { } pen)
            {
                return;
            }
            primitives.Add(new DrawLinePrimitive
            {
                Bounds = new Rectangle(from.X, from.Y, to.X - from.X, to.Y - from.Y),
                From = from,
                To = to,
                Pen = pen,
                SourceElementId = elementId,
            });
        }
    }
}
