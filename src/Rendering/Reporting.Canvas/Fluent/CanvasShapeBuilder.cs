using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Configures a rectangle or ellipse. Choose a stroke, a fill, or both.</summary>
public sealed class CanvasShapeBuilder : CanvasBoxBuilder<CanvasShapeBuilder>
{
    internal CanvasShapeBuilder() { }
    internal PenStyle? Pen { get; private set; }
    internal BrushStyle? Brush { get; private set; }

    /// <summary>Sets the outline. A null pen omits it.</summary>
    public CanvasShapeBuilder Stroke(PenStyle? pen)
    {
        Pen = pen;
        return this;
    }

    /// <summary>Sets the interior brush, including gradients. A null brush omits the fill.</summary>
    public CanvasShapeBuilder Fill(BrushStyle? brush)
    {
        Brush = brush;
        return this;
    }

    /// <summary>Sets a solid interior color.</summary>
    public CanvasShapeBuilder Fill(Color color) => Fill(new BrushStyle(color));
}
