using Reporting.Geometry;

namespace Reporting.Rendering.Fluent;

internal sealed class ContextTextMeasurer(IRenderingContext context) : ITextMeasurer
{
    public Size Measure(string text, TextStyle style, Unit? maxWidth = null)
        => context.MeasureText(text, style, maxWidth);
}
