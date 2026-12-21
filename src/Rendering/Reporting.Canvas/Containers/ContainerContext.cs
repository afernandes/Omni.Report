using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;

namespace Reporting.Rendering;

internal sealed class ContainerContext(IRenderingContext destination, ContainerTransform frame)
    : IClippingRenderingContext, IComposedTextContext, ITextMeasurer
{
    private int _depth;
    private bool _closed;

    private IRenderingContext Target => _closed ? throw new ObjectDisposedException(nameof(ContainerContext)) : destination;

    public void BeginPage(PhysicalPageSetup pageSetup) => throw new InvalidOperationException("A container cannot open a page.");
    public void EndPage() => throw new InvalidOperationException("A container cannot close a page.");

    public Size MeasureText(string text, TextStyle style, Unit? maxWidth = null) =>
        Target.MeasureText(text, style, maxWidth);

    public Size Measure(string text, TextStyle style, Unit? maxWidth = null) =>
        MeasureText(text, style, maxWidth);

    public Unit MeasureAscent(TextStyle style) => Target is ITextMeasurer measurer
        ? measurer.MeasureAscent(style) : Unit.FromPoint(style.Font.Size);

    private TextStyle Rotate(TextStyle style) => style with { Angle = (style.Angle + frame.Angle) % 360 };

    public void DrawText(string text, Rectangle bounds, TextStyle style) =>
        Target.DrawText(text, frame.Project(bounds), Rotate(style));

    public void DrawFormattedText(CanvasTextBlock block) =>
        new CanvasTextBlock(block.Content, frame.Project(block.Bounds), Rotate(block.Style)).Draw(Target);

    public void DrawLine(Point from, Point to, PenStyle pen) =>
        Target.DrawLine(frame.Project(from), frame.Project(to), pen);

    public void DrawRectangle(Rectangle bounds, PenStyle? pen, BrushStyle? fill) =>
        Target.DrawRectangle(frame.Project(bounds), pen, fill.Rotate(frame.Angle));

    public void DrawEllipse(Rectangle bounds, PenStyle? pen, BrushStyle? fill) =>
        Target.DrawEllipse(frame.Project(bounds), pen, fill.Rotate(frame.Angle));

    public void DrawImage(ReadOnlySpan<byte> imageData, Rectangle bounds, ImageSizing sizing = ImageSizing.Fit) =>
        DrawImage(imageData, bounds, sizing, 0);

    public void DrawImage(ReadOnlySpan<byte> imageData, Rectangle bounds, ImageSizing sizing, double angle) =>
        Target.DrawImage(imageData, frame.Project(bounds), sizing, (QuarterTurn.Validate(angle) + frame.Angle) % 360);

    public void DrawPath(Action<IPathBuilder> build, PenStyle? pen, BrushStyle? fill) =>
        Target.DrawPath(path => build(new ContainerPath(path, frame)), pen, fill.Rotate(frame.Angle));

    public void PushClip(Rectangle bounds, Unit cornerRadius)
    {
        Target.PushClip(frame.Project(bounds), cornerRadius);
        _depth++;
    }

    public void PopClip()
    {
        if (_depth == 0) throw new InvalidOperationException("Cannot pop the parent clip.");
        Target.PopClip();
        _depth--;
    }

    public void Dispose()
    {
        while (_depth > 0) PopClip();
        _closed = true;
    }
}
