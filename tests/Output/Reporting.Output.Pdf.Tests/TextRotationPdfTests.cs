using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class TextRotationPdfTests
{
    [Theory]
    [InlineData(35.5)]
    [InlineData(135)]
    [InlineData(315)]
    public void Export_FreeAngle_PreservesSelectableTextAndBaseline(double angle)
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.Text("Sales", text => text.At(10, 10).Size(50, 50).Center().Angle(angle)));
        using var stream = new MemoryStream();
        new SkiaPdfExporter().Export(recorder.ToRenderedReport(), stream);
        using var pdf = PdfDocument.Open(stream.ToArray());
        var result = Assert.Single(pdf.GetPages());
        Assert.Empty(result.GetImages());
        Assert.Equal("Sales", result.Text);
        Assert.All(result.Letters, glyph =>
        {
            var dx = glyph.EndBaseLine.X - glyph.StartBaseLine.X;
            var dy = glyph.EndBaseLine.Y - glyph.StartBaseLine.Y;
            var error = Math.Atan2(dy, dx) * 180 / Math.PI + angle;
            Assert.InRange(Math.Abs(Math.IEEERemainder(error, 360)), 0, 0.02);
        });
    }

    [Fact]
    public async Task ExportAsync_SelectedPackagePage_PreservesEveryTextBaselineWithoutRasterization()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        for (int number = 1; number <= 3; number++)
        {
            recorder.DrawPage(PageSetup.A4Portrait, page =>
            {
                for (int turn = 0; turn < 4; turn++)
                {
                    page.Text($"P{number}T{turn}", text => text.At(10 + turn * 40, 20).Size(30, 55).Angle(turn * 90));
                }
            });
        }
        using var file = new MemoryStream();
        RenderedReportFile.Save(recorder.ToRenderedReport(), file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        using var output = new MemoryStream();
        IReportExporter exporter = new SkiaPdfExporter();
        await exporter.ExportAsync(package, output, PageRange.Single(2));

        using var pdf = PdfDocument.Open(output.ToArray());
        var result = Assert.Single(pdf.GetPages());
        Assert.Empty(result.GetImages());
        Assert.Equal("P2T0P2T1P2T2P2T3", result.Text);
        // PDF uses an upward Y axis.
        var bearings = new[] { 0, -90, 180, 90 };
        for (int index = 0; index < result.Letters.Count; index++)
        {
            var glyph = result.Letters[index];
            var dx = glyph.EndBaseLine.X - glyph.StartBaseLine.X;
            var dy = glyph.EndBaseLine.Y - glyph.StartBaseLine.Y;
            var error = Math.Atan2(dy, dx) * 180 / Math.PI - bearings[index / 4];
            Assert.InRange(Math.Abs(Math.IEEERemainder(error, 360)), 0, 0.01);
        }
    }
}
