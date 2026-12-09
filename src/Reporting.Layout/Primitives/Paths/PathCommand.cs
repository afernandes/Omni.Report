using System.Text.Json.Serialization;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives.Paths;

/// <summary>An immutable operation in a portable vector path, in absolute page coordinates.</summary>
[JsonDerivedType(typeof(MovePathCommand), 0)]
[JsonDerivedType(typeof(LinePathCommand), 1)]
[JsonDerivedType(typeof(QuadraticPathCommand), 2)]
[JsonDerivedType(typeof(CubicPathCommand), 3)]
[JsonDerivedType(typeof(ArcPathCommand), 4)]
[JsonDerivedType(typeof(ClosePathCommand), 5)]
public abstract record PathCommand
{
    private protected PathCommand() { }

    internal abstract void Replay(IPathBuilder target);
}
