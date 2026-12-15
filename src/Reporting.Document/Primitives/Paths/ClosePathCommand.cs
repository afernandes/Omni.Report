using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>Closes the current subpath.</summary>
public sealed record ClosePathCommand : PathCommand
{
    internal override void Replay(IPathBuilder target) => target.Close();
}
