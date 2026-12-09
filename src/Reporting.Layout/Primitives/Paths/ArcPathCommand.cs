using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>Adds the inscribed elliptical arc with its original start and sweep angles.</summary>
public sealed record ArcPathCommand(Rectangle Bounds, double StartAngleDegrees, double SweepDegrees) : PathCommand
{
    internal override void Replay(IPathBuilder target) => target.Arc(Bounds, StartAngleDegrees, SweepDegrees);
}
