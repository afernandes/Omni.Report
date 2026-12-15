using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>Draws a cubic Bézier segment.</summary>
public sealed record CubicPathCommand(Point FirstControl, Point SecondControl, Point End) : PathCommand
{
    internal override void Replay(IPathBuilder target) => target.CubicTo(FirstControl, SecondControl, End);
}
