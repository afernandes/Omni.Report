using Reporting.Geometry;

namespace Reporting.Rendering.Fluent;

/// <summary>Specifies the two endpoints of a straight line.</summary>
public sealed class CanvasLineBuilder
{
    internal CanvasLineBuilder() { }
    internal Point Start { get; private set; }
    internal Point End { get; private set; }

    /// <summary>Sets the start point in millimeters.</summary>
    public CanvasLineBuilder From(double xMm, double yMm) => From(xMm.Mm(), yMm.Mm());

    /// <summary>Sets the start point in physical units.</summary>
    public CanvasLineBuilder From(Unit x, Unit y) => From(new Point(x, y));

    /// <summary>Sets the start point.</summary>
    public CanvasLineBuilder From(Point point)
    {
        Start = point;
        return this;
    }

    /// <summary>Sets the end point in millimeters.</summary>
    public CanvasLineBuilder To(double xMm, double yMm) => To(xMm.Mm(), yMm.Mm());

    /// <summary>Sets the end point in physical units.</summary>
    public CanvasLineBuilder To(Unit x, Unit y) => To(new Point(x, y));

    /// <summary>Sets the end point.</summary>
    public CanvasLineBuilder To(Point point)
    {
        End = point;
        return this;
    }
}
