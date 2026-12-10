using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class WatermarkPdfTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Export_MarkedCanvasPage_ReplaysTextAndImageOnce(bool continuous)
    {
        var setup = new PageSetup(continuous ? PaperSize.Thermal80 : PaperSize.A4) { Watermark = new PageWatermark
        {
            Text = new WatermarkText("DRAFT") { Font = new Font("Arial", 18), Opacity = 1, Layer = WatermarkLayer.Foreground },
            Image = new WatermarkImage(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=")) { Mode = WatermarkImageMode.Center }
        } };
        void Draw(IRenderingContext context) => context.DrawPage(setup, page =>
            page.Text("Invoice", new Rectangle(5.Mm(), 20.Mm(), 40.Mm(), 10.Mm()), TextStyle.Default));

        using var direct = new MemoryStream();
        using (var canvas = new SkiaPdfRenderingContext(direct, leaveOpen: true)) Draw(canvas);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        Draw(recorder);
        using var saved = new MemoryStream();
        new SkiaPdfExporter().Export(recorder.ToRenderedReport(), saved);
        foreach (var bytes in new[] { direct.ToArray(), saved.ToArray() })
        {
            using var pdf = PdfDocument.Open(bytes);
            var page = Assert.Single(pdf.GetPages());
            Assert.Equal("InvoiceDRAFT", page.Text);
            Assert.Single(page.GetImages());
            if (continuous) Assert.InRange((double)page.Height, 40, 100);
        }
    }
}
