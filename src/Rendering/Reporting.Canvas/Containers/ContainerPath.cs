using Reporting.Geometry;

namespace Reporting.Rendering;

internal sealed class ContainerPath(IPathBuilder target, ContainerTransform frame) : IPathBuilder
{
    public IPathBuilder MoveTo(Point point)
    {
        target.MoveTo(frame.Project(point));
        return this;
    }

    public IPathBuilder LineTo(Point point)
    {
        target.LineTo(frame.Project(point));
        return this;
    }

    public IPathBuilder QuadraticTo(Point control, Point end)
    {
        target.QuadraticTo(frame.Project(control), frame.Project(end));
        return this;
    }

    public IPathBuilder CubicTo(Point c1, Point c2, Point end)
    {
        target.CubicTo(frame.Project(c1), frame.Project(c2), frame.Project(end));
        return this;
    }

    public IPathBuilder Arc(Rectangle bounds, double startAngleDegrees, double sweepDegrees)
    {
        target.Arc(frame.Project(bounds), startAngleDegrees + frame.Angle, sweepDegrees);
        return this;
    }

    public IPathBuilder Close()
    {
        target.Close();
        return this;
    }
}
