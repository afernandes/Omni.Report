using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>Starts a subpath at an absolute point.</summary>
public sealed record MovePathCommand(Point End) : PathCommand
{
    internal override void Replay(IPathBuilder target) => target.MoveTo(End);
}
