using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;

namespace Reporting.Rendering.Tests;

internal class ExternalDrawingContext : IRenderingContext
{
    protected RecordingRenderingContext Recorder { get; } = new(new AverageWidthTextMeasurer());

    public RenderedReport Report => Recorder.ToRenderedReport();
    public void BeginPage(PhysicalPageSetup pageSetup) => Recorder.BeginPage(pageSetup);
    public void EndPage() => Recorder.EndPage();
    public void DrawText(string text, Rectangle bounds, TextStyle style) => Recorder.DrawText(text, bounds, style);
    public void DrawLine(Point from, Point to, PenStyle pen) => Recorder.DrawLine(from, to, pen);
    public void DrawRectangle(Rectangle bounds, PenStyle? pen, BrushStyle? fill) => Recorder.DrawRectangle(bounds, pen, fill);
    public void DrawEllipse(Rectangle bounds, PenStyle? pen, BrushStyle? fill) => Recorder.DrawEllipse(bounds, pen, fill);
    public void DrawImage(ReadOnlySpan<byte> imageData, Rectangle bounds, ImageSizing sizing)
        => Recorder.DrawImage(imageData, bounds, sizing);
    public void DrawPath(Action<IPathBuilder> build, PenStyle? pen, BrushStyle? fill) => Recorder.DrawPath(build, pen, fill);
    public Size MeasureText(string text, TextStyle style, Unit? maxWidth) => Recorder.MeasureText(text, style, maxWidth);
    public void Dispose() => Recorder.Dispose();
}
