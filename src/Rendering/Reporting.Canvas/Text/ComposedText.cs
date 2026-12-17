using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Logical text and its measured, positioned lines.</summary>
public sealed record ComposedText(string Text, Unit Height, EquatableArray<ComposedLine> Lines)
{
    /// <summary>Positions natural lines inside a fixed height without remeasuring the text.</summary>
    public EquatableArray<ComposedLine> PositionLines(Unit height, VerticalAlignment alignment)
    {
        var extra = height - Height;
        var shift = alignment switch
        {
            VerticalAlignment.Middle => extra / 2,
            VerticalAlignment.Bottom => extra,
            _ => Unit.Zero
        };
        return shift == Unit.Zero ? Lines : EquatableArray.From(Lines.Select(line => line.Move(shift)));
    }
}
