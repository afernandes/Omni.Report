using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Layout.Primitives.Paths;
using Reporting.Rendering;

namespace Reporting.Layout.Internal;

internal sealed class RecordingPathBuilder : IPathBuilder
{
    private readonly List<PathCommand> _commands = [];
    private Rectangle? _bounds;

    public DrawPathPrimitive Snapshot(PenStyle? pen, BrushStyle? fill) => new()
    {
        Commands = new(_commands),
        Bounds = _bounds ?? Rectangle.Empty,
        Pen = pen,
        Fill = fill
    };

    public IPathBuilder MoveTo(Point point)
    {
        Include(point);
        _commands.Add(new MovePathCommand(point));
        return this;
    }

    public IPathBuilder LineTo(Point point)
    {
        IncludeSegmentEnd(point);
        _commands.Add(new LinePathCommand(point));
        return this;
    }

    public IPathBuilder QuadraticTo(Point control, Point end)
    {
        IncludeSegmentEnd(end);
        Include(control);
        _commands.Add(new QuadraticPathCommand(control, end));
        return this;
    }

    public IPathBuilder CubicTo(Point c1, Point c2, Point end)
    {
        IncludeSegmentEnd(end);
        Include(c1);
        Include(c2);
        _commands.Add(new CubicPathCommand(c1, c2, end));
        return this;
    }

    public IPathBuilder Arc(Rectangle bounds, double startAngleDegrees, double sweepDegrees)
    {
        Include(bounds.Location);
        Include(new Point(bounds.Right, bounds.Bottom));
        _commands.Add(new ArcPathCommand(bounds, startAngleDegrees, sweepDegrees));
        return this;
    }

    public IPathBuilder Close()
    {
        _commands.Add(new ClosePathCommand());
        return this;
    }

    private void IncludeSegmentEnd(Point end)
    {
        if (_bounds is null) Include(Point.Origin);
        Include(end);
    }

    // The control hull and arc box conservatively enclose the curve at every resolution.
    private void Include(Point point)
    {
        if (_bounds is not { } current)
        {
            _bounds = Rectangle.FromLocationSize(point, default);
            return;
        }

        var left = point.X < current.X ? point.X : current.X;
        var top = point.Y < current.Y ? point.Y : current.Y;
        var right = point.X > current.Right ? point.X : current.Right;
        var bottom = point.Y > current.Bottom ? point.Y : current.Bottom;
        _bounds = new Rectangle(left, top, right - left, bottom - top);
    }
}
