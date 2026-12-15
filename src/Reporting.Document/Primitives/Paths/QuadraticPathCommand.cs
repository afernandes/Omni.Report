using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>Draws a quadratic Bézier segment.</summary>
public sealed record QuadraticPathCommand(Point Control, Point End) : PathCommand
{
    internal override void Replay(IPathBuilder target) => target.QuadraticTo(Control, End);
}
