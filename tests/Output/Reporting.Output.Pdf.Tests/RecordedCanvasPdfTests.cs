using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class RecordedCanvasPdfTests
{
    [Fact]
    public void Export_CurveWithinNestedRoundedClips_MatchesDirectPdfDrawingOperations()
    {
        var outer = new Rectangle(10.Mm(), 10.Mm(), 32.Mm(), 36.Mm());
        var inner = new Rectangle(18.Mm(), 5.Mm(), 30.Mm(), 28.Mm());
        var area = new Rectangle(0.Mm(), 0.Mm(), 60.Mm(), 55.Mm());
        void Draw(IRenderingContext context)
        {
            context.BeginPage(PageSetup.A4Portrait);
            context.PushClip(outer, 7.Mm());
            context.DrawRectangle(area, null, new BrushStyle(Color.Red));
            context.PushClip(inner, 6.Mm());
            context.DrawRectangle(area, null, new BrushStyle(Color.Blue));
            context.DrawPath(path => path.MoveTo(area.Location)
                .CubicTo(outer.Location, new Point(inner.Right, outer.Y), new Point(inner.Right, inner.Bottom))
                .Arc(inner, 20, -245), PenStyle.Default, null);
            context.PopClip();
            context.DrawEllipse(area, PenStyle.Default, null);
            context.PopClip();
            context.EndPage();
        }

        using var directBytes = new MemoryStream();
        using (var direct = new SkiaPdfRenderingContext(directBytes, leaveOpen: true)) Draw(direct);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        Draw(recorder);
        using var recordedBytes = new MemoryStream();
        new SkiaPdfExporter().Export(recorder.ToRenderedReport(), recordedBytes);

        Assert.Equal(ReadDrawingOperations(directBytes), ReadDrawingOperations(recordedBytes));
    }

    private static byte[] ReadDrawingOperations(MemoryStream bytes)
    {
        using var document = PdfDocument.Open(bytes.ToArray());
        var page = document.GetPage(1);
        Assert.NotEmpty(page.Paths);
        using var content = new MemoryStream();
        foreach (var operation in page.Operations) operation.Write(content);
        return content.ToArray();
    }
}
