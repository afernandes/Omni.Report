using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class PhysicalPageSetupTests
{
    [Fact]
    public void DrawPage_PhysicalSheet_PreservesGeometryAndWatermarkWhenRecorded()
    {
        var sheet = new PhysicalPageSetup(PaperSize.A4, Orientation.Landscape, Thickness.Uniform(7.Mm()))
        {
            Watermark = new PageWatermark { Text = new WatermarkText("Draft") }
        };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());

        recorder.DrawPage(sheet, page =>
        {
            Assert.Same(recorder, page.Context);
            Assert.Same(sheet, page.Setup);
            Assert.Equal(PaperSize.A4.Height - 7.Mm() - 7.Mm(), page.Setup.ContentWidth);
        });

        var recorded = Assert.Single(recorder.Pages).PageSetup;
        Assert.Equal(sheet.Paper, recorded.Paper);
        Assert.Equal(sheet.Orientation, recorded.Orientation);
        Assert.Equal(sheet.Margins, recorded.Margins);
        Assert.Equal(sheet.Watermark, recorded.Watermark);
        Assert.Equal(1, recorded.Columns);
        Assert.Null(recorded.Labels);
    }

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

        Assert.Equal(setup, Assert.Single(recorder.Pages).PageSetup);
    }

    [Fact]
    public void DrawPage_PhysicalAndReportDefaults_ProduceIdenticalPixels()
    {
        using var renderer = new SkiaRenderingContext();
        foreach (var sheet in new[] { PhysicalPageSetup.A4Portrait, PageSetup.A4Portrait })
        {
            renderer.DrawPage(sheet, page => page.Context.DrawRectangle(
                new Rectangle(10.Mm(), 15.Mm(), 30.Mm(), 40.Mm()), null, new BrushStyle(Styling.Color.Blue)));
        }

        Assert.Equal(renderer.GetPagePng(0), renderer.GetPagePng(1));
    }
}
