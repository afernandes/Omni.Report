using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>Draws a straight segment.</summary>
public sealed record LinePathCommand(Point End) : PathCommand
{
    internal override void Replay(IPathBuilder target) => target.LineTo(End);
}
