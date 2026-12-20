using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;

namespace Reporting.Rendering;

/// <summary>Pure text-measurement surface — exposed to the layout engine for measuring
/// without owning a full rendering context (e.g. during pagination).</summary>
public interface ITextMeasurer
{
    /// <summary>Measures the space <paramref name="text"/> would occupy in <paramref name="style"/>,
    /// wrapping within <paramref name="maxWidth"/> on the local text axis when one is given.
    /// The result uses physical page axes. For vertical text pass the height of the control.</summary>
    Size Measure(string text, TextStyle style, Unit? maxWidth = null);

    /// <summary>Distance from the top of a line to its baseline. Font backends can supply exact metrics.</summary>
    Unit MeasureAscent(TextStyle style) => Unit.FromPoint(style.Font.Size);
}
