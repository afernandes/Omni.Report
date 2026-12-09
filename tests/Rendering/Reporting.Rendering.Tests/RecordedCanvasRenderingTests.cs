using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class RecordedCanvasRenderingTests
{
    [Fact]
    public void Play_OverlappingRoundedClipsAndCompoundPath_MatchesDirectPixels()
    {
        using var direct = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(direct);
        DrawPage(direct);
        DrawPage(recorder);
        using var replay = new SkiaRenderingContext();
        RenderedReportPlayer.Play(recorder.ToRenderedReport(), replay);
        Assert.Equal(direct.GetPagePng(0), replay.GetPagePng(0));
    }

    private static void DrawPage(IRenderingContext context)
    {
        var outer = new Rectangle(10.Mm(), 10.Mm(), 35.Mm(), 28.Mm());
        var inner = new Rectangle(18.Mm(), 5.Mm(), 32.Mm(), 26.Mm());
        var large = new Rectangle(0.Mm(), 0.Mm(), 65.Mm(), 55.Mm());
        var pen = new PenStyle(Color.Black, 2.Pt());
        context.BeginPage(PageSetup.A4Portrait);
        context.PushClip(outer, 7.Mm());
        context.DrawRectangle(large, null, new BrushStyle(Color.Gray));
        context.PushClip(inner, 6.Mm());
        context.DrawRectangle(large, null, new BrushStyle(Color.Blue));
        context.DrawPath(path => path.MoveTo(outer.Location)
            .CubicTo(new Point(50.Mm(), 5.Mm()), new Point(25.Mm(), 40.Mm()), inner.Location)
            .QuadraticTo(new Point(3.Mm(), 32.Mm()), new Point(20.Mm(), 25.Mm())).Close()
            .Arc(inner, 32.5, -275.25), pen, new BrushStyle(Color.Red));
        context.PopClip();
        context.DrawLine(new Point(0.Mm(), 35.Mm()), new Point(55.Mm(), 35.Mm()), pen);
        context.PopClip();
        context.DrawEllipse(new Rectangle(48.Mm(), 7.Mm(), 4.Mm(), 4.Mm()), pen, null);
        context.EndPage();
    }
}
