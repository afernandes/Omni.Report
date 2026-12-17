using Reporting.Common;
using Reporting.Geometry;

namespace Reporting.Rendering;

/// <summary>A physical line and its logical interval, including any following hard break.</summary>
public sealed record ComposedLine(int Start, int Length, Unit Top, Unit Height, EquatableArray<TextFragment> Fragments)
{
    /// <summary>Translates a line vertically and rebases its offsets for a page slice.</summary>
    public ComposedLine Move(Unit dy, int start = 0) => this with
    {
        Top = Top + dy,
        Start = Start - start,
        Fragments = EquatableArray.From(Fragments.Select(part => part with
        {
            Start = part.Start - start,
            Bounds = part.Bounds with { Y = part.Bounds.Y + dy }
        }))
    };
}
