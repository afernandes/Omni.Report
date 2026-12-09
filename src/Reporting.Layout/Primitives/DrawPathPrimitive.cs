using Reporting.Common;
using Reporting.Layout.Primitives.Paths;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives;

/// <summary>A free-form vector path, with ordered subpaths and optional stroke and fill.</summary>
public sealed record DrawPathPrimitive : LayoutPrimitive
{
    /// <summary>The original path operations in drawing order.</summary>
    public required EquatableArray<PathCommand> Commands { get; init; }

    /// <summary>The stroke applied to the entire path.</summary>
    public PenStyle? Pen { get; init; }

    /// <summary>The brush applied to the entire path.</summary>
    public BrushStyle? Fill { get; init; }

    /// <summary>Reconstructs the original path on the target backend.</summary>
    public void BuildPath(IPathBuilder target)
    {
        ArgumentNullException.ThrowIfNull(target);
        foreach (var command in Commands)
        {
            command.Replay(target);
        }
    }
}
