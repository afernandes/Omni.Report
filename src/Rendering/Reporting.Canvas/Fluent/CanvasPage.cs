using Reporting.Geometry;
using Reporting.Paper;

namespace Reporting.Rendering.Fluent;

/// <summary>Draws on the current page in call order. Each configuration callback completes
/// before its primitive is emitted.</summary>
public sealed class CanvasPage
{
    private IRenderingContext? _context;

    internal CanvasPage(IRenderingContext context, PhysicalPageSetup setup)
    {
        _context = context;
        Setup = setup;
    }

    /// <summary>The original, caller-owned rendering context, available during the page callback.</summary>
    public IRenderingContext Context => _context ?? throw new InvalidOperationException("The page has ended.");

    /// <summary>The physical dimensions and margins supplied when opening this page.</summary>
    public PhysicalPageSetup Setup { get; }

    internal void Close() => _context = null;

    /// <summary>Measures text using the current rendering context and optional wrapping width.</summary>
    public Size MeasureText(string text, TextStyle style, Unit? maxWidth = null) =>
        Context.MeasureText(text, style, maxWidth);

    /// <summary>Resolves a document message before configuring or measuring its text.</summary>
    public void Text(Globalization.ReportMessages messages, string key, string original, Action<CanvasTextBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(messages);
        Text(messages.Text(key, original), configure);
    }

    /// <summary>Draws text immediately using an existing rectangle and text style.</summary>
    public void Text(string text, Rectangle bounds, TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(style);
        Context.DrawText(text, bounds, style);
    }

    /// <summary>Draws text with the configured bounds and style.</summary>
    public void Text(string text, Action<CanvasTextBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasTextBuilder();
        configure(builder);
        Context.DrawText(text, builder.DrawingBounds, builder.TextStyle);
    }

    /// <summary>Composes the text without painting. The returned block can be drawn on any page.</summary>
    public CanvasTextBlock MeasureFormattedText(Action<CanvasFormattedTextBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasFormattedTextBuilder();
        configure(builder);
        return builder.Compose(Context as ITextMeasurer ?? new ContextTextMeasurer(Context));
    }

    /// <summary>Draws a single block in absolute coordinates. The caller controls page breaks.</summary>
    public void FormattedText(Action<CanvasFormattedTextBuilder> configure)
        => MeasureFormattedText(configure).Draw(Context);

    /// <summary>Draws a line between the configured absolute points, using the default pen if omitted.</summary>
    public void Line(Action<CanvasLineBuilder> configure, PenStyle? pen = null)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasLineBuilder();
        configure(builder);
        Context.DrawLine(builder.Start, builder.End, pen ?? PenStyle.Default);
    }

    /// <summary>Draws a rectangle with the specified stroke, fill, or both.</summary>
    public void Rectangle(Action<CanvasShapeBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasShapeBuilder();
        configure(builder);
        Context.DrawRectangle(builder.DrawingBounds, builder.Pen, builder.Brush);
    }

    /// <summary>Draws an ellipse inscribed in the configured bounds.</summary>
    public void Ellipse(Action<CanvasShapeBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasShapeBuilder();
        configure(builder);
        Context.DrawEllipse(builder.DrawingBounds, builder.Pen, builder.Brush);
    }

    /// <summary>Draws a linear barcode from normalized left, top, right and bottom edges.</summary>
    public void Barcode(IEnumerable<(double Left, double Top, double Right, double Bottom)> bars,
        Action<CanvasBarcodeBuilder> configure) => DrawSymbol(bars, configure, false);

    /// <summary>Draws a square QR symbol from normalized module edges, preserving quiet zones.</summary>
    public void QrCode(IEnumerable<(double Left, double Top, double Right, double Bottom)> bars,
        Action<CanvasBarcodeBuilder> configure) => DrawSymbol(bars, configure, true);

    /// <summary>Fits a rectangular or square matrix using its full module dimensions, including quiet zones.</summary>
    public void MatrixCode(IEnumerable<(double Left, double Top, double Right, double Bottom)> bars,
        double viewBoxWidth, double viewBoxHeight, Action<CanvasBarcodeBuilder> configure) =>
        DrawSymbol(bars, configure, false, (viewBoxWidth, viewBoxHeight));

    private void DrawSymbol(IEnumerable<(double, double, double, double)> bars,
        Action<CanvasBarcodeBuilder> configure, bool square, (double Width, double Height)? matrix = null)
    {
        ArgumentNullException.ThrowIfNull(bars);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasBarcodeBuilder();
        configure(builder);
        builder.Draw(Context, bars, square, matrix);
    }

    /// <summary>Draws the encoded image immediately with the configured position and sizing.</summary>
    public void Image(ReadOnlySpan<byte> data, Action<CanvasImageBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new CanvasImageBuilder();
        configure(builder);
        Context.DrawImage(data, builder.DrawingBounds, builder.ImageSizing, builder.Rotation);
    }

    /// <summary>Draws a vector path using the backend's path builder, stroke and fill.</summary>
    public void Path(Action<IPathBuilder> build, PenStyle? pen = null, BrushStyle? fill = null)
    {
        ArgumentNullException.ThrowIfNull(build);
        Context.DrawPath(build, pen, fill);
    }

    /// <summary>Clips drawing to absolute page bounds until the callback ends. Nested clips
    /// follow the supplied backend's clipping semantics.</summary>
    public void Clip(Rectangle bounds, Action<CanvasPage> draw, Unit cornerRadius = default)
    {
        ArgumentNullException.ThrowIfNull(draw);
        var context = Context;
        context.PushClip(bounds, cornerRadius);
        try
        {
            draw(this);
        }
        finally
        {
            context.PopClip();
        }
    }
}
