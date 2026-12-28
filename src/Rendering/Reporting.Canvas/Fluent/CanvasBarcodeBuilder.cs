using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Places an encoded vector symbol without requiring an encoder in the canvas package.</summary>
public sealed class CanvasBarcodeBuilder : CanvasBoxBuilder<CanvasBarcodeBuilder>
{
    private double _angle;
    private string? _caption;
    private TextStyle _style = TextStyle.Default;

    internal CanvasBarcodeBuilder() { }

    /// <summary>Resolves a configured box before encoding a symbol that depends on its physical size.</summary>
    public static (Rectangle Bounds, double Angle, string? Caption, TextStyle Style) Resolve(Action<CanvasBarcodeBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasBarcodeBuilder();
        configure(builder);
        return (builder.DrawingBounds, builder._angle, builder._caption, builder._style);
    }

    /// <summary>Rotates both modules and caption clockwise in quarter turns.</summary>
    public CanvasBarcodeBuilder Angle(double angle)
    {
        _angle = QuarterTurn.Validate(angle);
        return this;
    }

    /// <summary>Sets the ink and optional caption font.</summary>
    public CanvasBarcodeBuilder Style(TextStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Adds a human-readable strip to a supported symbol.</summary>
    public CanvasBarcodeBuilder Caption(string text)
    {
        _caption = text;
        return this;
    }

    internal void Draw(IRenderingContext context, IEnumerable<(double, double, double, double)> bars, bool square,
        (double Width, double Height)? matrix = null)
    {
        var layout = matrix is { } size
            ? BarcodeLayout.Proportional(DrawingBounds, _angle, size.Width, size.Height)
            : new BarcodeLayout(DrawingBounds, _angle, square, !string.IsNullOrEmpty(_caption));
        var brush = new BrushStyle(_style.ForeColor);
        foreach (var bar in layout.Project(bars)) context.DrawRectangle(bar, null, brush);
        if (layout.Caption is { } strip) context.DrawText(_caption!, strip, layout.CaptionStyle(_style));
    }
}
