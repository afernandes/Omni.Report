using System.Text.Json;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Layout.Primitives;
using Reporting.Layout.Primitives.Paths;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Styling;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class RecordedCanvasTests
{
    [Fact]
    public void BeginPage_ReportSheet_PreservesFlowSettingsWhenRecorded()
    {
        var setup = PageSetup.A4Portrait with
        {
            Columns = 3,
            ColumnSpacing = 4.Mm(),
            Labels = new LabelLayout(30.Mm(), 2.Mm())
        };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());

        recorder.BeginPage(setup);
        recorder.EndPage();

        var page = Assert.Single(recorder.Pages);
        Assert.Equal(setup, page.PageSetup);

        using var prepared = new PreparedReport("Labels", new PreparedReportOptions());
        prepared.Append(page);
        using var output = new MemoryStream();
        RenderedReportFile.SavePackage(prepared, output);
        output.Position = 0;
        using var package = RenderedReportFile.OpenPackage(output);
        Assert.Equal("Labels", package.Name);
        Assert.Equal(setup.PageWidth, package.GetPage(0).PageSetup.PageWidth);
        Assert.Equal(setup, Assert.Single(prepared.ToRenderedReport().Pages).PageSetup);

        using var stream = new MemoryStream();
        RenderedReportFile.Save(recorder.ToRenderedReport(), stream);
        stream.Position = 0;
        var portable = Assert.Single(RenderedReportFile.Load(stream).Pages);
        Assert.IsType<PhysicalPageSetup>(portable.PageSetup);
        Assert.Equal(setup.PageWidth, portable.PageSetup.PageWidth);
        Assert.Equal(setup.Margins, portable.PageSetup.Margins);
    }

    [Fact]
    public void GetPage_CompoundPathAndNestedClips_RoundTripsWithoutReexecutingCallback()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        var outer = new Rectangle(5.Mm(), 5.Mm(), 24.Mm(), 35.Mm());
        var inner = new Rectangle(10.Mm(), 2.Mm(), 25.Mm(), 25.Mm());
        var start = new Point(2.Mm(), 3.Mm());
        var control = new Point(8.Mm(), 20.Mm());
        var end = new Point(25.Mm(), 7.Mm());
        var pen = new PenStyle(Color.Red, 1.Pt());
        var fill = new BrushStyle(Color.Blue);
        int calls = 0;
        IPathBuilder? captured = null;
        recorder.BeginPage(PageSetup.A4Portrait);
        recorder.PushClip(outer, 4.Mm());
        recorder.PushClip(inner, 2.Mm());
        recorder.DrawPath(path =>
        {
            captured = path;
            calls++;
            path.MoveTo(start).LineTo(end).QuadraticTo(control, start).CubicTo(start, control, end)
                .Close().MoveTo(end).Arc(inner, 15.5, -240.25);
        }, pen, fill);
        captured!.LineTo(Point.Origin);
        recorder.PopClip();
        recorder.DrawText("Outer", outer, TextStyle.Default);
        recorder.EndPage();
        recorder.BeginPage(PageSetup.A4Portrait);
        recorder.DrawEllipse(inner, pen, fill);
        var report = recorder.ToRenderedReport();

        using var prepared = new PreparedReport("Canvas", new PreparedReportOptions());
        foreach (var page in report.Pages) prepared.Append(page);
        var restored = prepared.ToRenderedReport();
        Assert.Equal(report.Pages, restored.Pages);
        var path = Assert.IsType<DrawPathPrimitive>(restored.Pages[0].Primitives[0]);
        Assert.Equal(new Rectangle(start.X, inner.Y, inner.Right - start.X, inner.Height), path.Bounds);
        Assert.Equal(pen, path.Pen);
        Assert.Equal(fill, path.Fill);
        Assert.Equal(outer, path.ClipBounds);
        Assert.Equal(4.Mm(), path.ClipCornerRadius);
        Assert.Equal(new CanvasClip(inner, 2.Mm()), Assert.Single(path.AdditionalClips));
        Assert.Equal(new PathCommand[] { new MovePathCommand(start), new LinePathCommand(end),
            new QuadraticPathCommand(control, start), new CubicPathCommand(start, control, end),
            new ClosePathCommand(), new MovePathCommand(end), new ArcPathCommand(inner, 15.5, -240.25) },
            path.Commands.ToArray());
        Assert.Empty(restored.Pages[0].Primitives[1].AdditionalClips);
        Assert.Equal(outer, restored.Pages[0].Primitives[1].ClipBounds);
        Assert.Null(restored.Pages[1].Primitives[0].ClipBounds);

        using var replay = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        RenderedReportPlayer.Play(restored, replay);
        Assert.Equal(report.Pages, replay.ToRenderedReport().Pages);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void DrawPath_CallbackThrows_DiscardsPartialPathAndPreservesOtherDraws()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.BeginPage(PageSetup.A4Portrait);
        recorder.DrawRectangle(Rectangle.Empty, null, BrushStyle.Black);
        Assert.Throws<FormatException>(() => recorder.DrawPath(path =>
        {
            path.MoveTo(Point.Origin);
            throw new FormatException();
        }, PenStyle.Default, null));
        recorder.DrawLine(Point.Origin, Point.Origin, PenStyle.Default);
        var page = Assert.Single(recorder.ToRenderedReport().Pages);
        Assert.Collection(page.Primitives, p => Assert.IsType<DrawRectanglePrimitive>(p),
            p => Assert.IsType<DrawLinePrimitive>(p));
    }

    [Fact]
    public void DrawWithClips_SharedScopesAndDrawFailure_RestoresOnlyTheExitedScopes()
    {
        var outer = new Rectangle(5.Mm(), 5.Mm(), 25.Mm(), 30.Mm());
        var inner = new Rectangle(8.Mm(), 6.Mm(), 10.Mm(), 16.Mm());
        var outside = new DrawRectanglePrimitive { ClipBounds = outer };
        var inside = outside with { AdditionalClips = new[] { new CanvasClip(inner, 2.Mm()) } };
        var calls = new List<string>();
        RenderedReportPlayer.DrawWithClips([outside, inside, inside, outside],
            (box, _) => calls.Add(box == outer ? "outer" : "inner"),
            () => calls.Add("pop"), _ => calls.Add("draw"));
        Assert.Equal(new[] { "outer", "draw", "inner", "draw", "draw", "pop", "draw", "pop" }, calls);

        calls.Clear();
        Assert.Throws<FormatException>(() => RenderedReportPlayer.DrawWithClips([inside],
            (box, _) => calls.Add(box == outer ? "outer" : "inner"),
            () => calls.Add("pop"), _ => throw new FormatException()));
        Assert.Equal(new[] { "outer", "inner", "pop", "pop" }, calls);
    }

    [Fact]
    public void Deserialize_LegacyPreparedPage_RetainsPolygonAndSingleRoundedClip()
    {
        const string legacyPage = """
            {"PageNumber":1,"PageSetup":{"Paper":{"Name":"A4","Width":{"Mils":8268},"Height":{"Mils":11693}}},
             "Primitives":[{"$type":5,"Closed":false,"Points":[{"X":{"Mils":10},"Y":{"Mils":20}}],
               "ClipBounds":{"X":{"Mils":0},"Y":{"Mils":0},"Width":{"Mils":50},"Height":{"Mils":60}},
               "ClipCornerRadius":{"Mils":3}}]}
            """;
        var page = JsonSerializer.Deserialize<RenderedPage>(legacyPage, PreparedPageCache.Options)!;
        var polygon = Assert.IsType<DrawPolygonPrimitive>(Assert.Single(page.Primitives));
        Assert.False(polygon.Closed);
        Assert.Equal(new Point(new Unit(10), new Unit(20)), Assert.Single(polygon.Points));
        Assert.Equal(new Unit(50), polygon.ClipBounds!.Value.Width);
        Assert.Equal(new Unit(3), polygon.ClipCornerRadius);
        Assert.Empty(polygon.AdditionalClips);
    }
}
