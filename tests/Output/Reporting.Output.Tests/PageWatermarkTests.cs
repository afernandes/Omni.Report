using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Output.Csv;
using Reporting.Output.Html;
using Reporting.Output.Image;
using Reporting.Output.Json;
using Reporting.Output.Markdown;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using SkiaSharp;
using Xunit;

namespace Reporting.Output.Tests;

public sealed class PageWatermarkTests
{
    private static readonly PaperSize Paper = new("Proof", Unit.FromInch(1), Unit.FromInch(2));
    private static readonly byte[] Logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");

    [Theory]
    [InlineData(WatermarkImageMode.Normal, 2, 4)]
    [InlineData(WatermarkImageMode.Center, 46, 94)]
    [InlineData(WatermarkImageMode.Stretch, 10, 160)]
    [InlineData(WatermarkImageMode.Zoom, 12, 80)]
    [InlineData(WatermarkImageMode.Tile, 89, 185)]
    public void PlayPage_ImageModes_ComposeAlphaAndReplayIdentically(WatermarkImageMode mode, int x, int y)
    {
        var page = new PageSetup(Paper) { Watermark = new PageWatermark
        {
            Image = new WatermarkImage(Logo) { Mode = mode, Opacity = 0.5 }
        } };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        int draws = 0;
        recorder.DrawPage(page, canvas =>
        {
            draws++;
            canvas.Context.DrawRectangle(new Rectangle(0.Mm(), 3.Mm(), 2.Mm(), 2.Mm()), null, new BrushStyle(Color.Blue));
        });
        var report = recorder.ToRenderedReport();
        using var raster = new SkiaRenderingContext(96);
        RenderedReportPlayer.Play(report, raster);
        RenderedReportPlayer.Play(report, raster);
        Assert.Equal(1, draws);
        Assert.Equal(raster.GetPagePng(0), raster.GetPagePng(1));
        using var bitmap = SKBitmap.Decode(raster.GetPagePng(0));
        var pixel = bitmap.GetPixel(x, y);
        Assert.Equal(255, pixel.Red);
        Assert.InRange(pixel.Green, (byte)188, (byte)194);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(2, 14));
        using var output = new MemoryStream();
        new PngImageExporter(dpi: 96).Export(report, output);
        using var exported = SKBitmap.Decode(output.ToArray());
        Assert.Equal(pixel, exported.GetPixel(x, y));
    }

    [Fact]
    public void Export_CombinedWatermark_KeepsLayerOrderAndDecorationOutsideData()
    {
        var setup = new PageSetup(Paper) { Watermark = new PageWatermark
        {
            Text = new WatermarkText("DRAFT") { Layer = WatermarkLayer.Foreground, Opacity = 1,
                Font = new Font("Arial", 12) },
            Image = new WatermarkImage(Logo) { Mode = WatermarkImageMode.Tile }
        } };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(setup, page => page.Text("Invoice", new Rectangle(0.Mm(), 12.Mm(), 24.Mm(), 12.Mm()), TextStyle.Default));
        var report = recorder.ToRenderedReport();
        string svg = new SvgExporter().RenderPage(report.Pages[0]).SvgMarkup;
        var elements = XDocument.Parse(svg).Descendants().ToList();
        int pattern = elements.FindIndex(e => e.Name.LocalName == "pattern");
        int content = elements.FindIndex(e => e.Name.LocalName == "text" && e.Value == "Invoice");
        int foreground = elements.FindIndex(e => e.Name.LocalName == "text" && e.Value == "DRAFT");
        Assert.True(pattern >= 0 && pattern < content && content < foreground);
        Assert.Contains("DRAFT", Encoding.UTF8.GetString(new SvgHtmlExporter().ExportToBytes(report)));
        Assert.DoesNotContain("DRAFT", Encoding.UTF8.GetString(new CsvExporter().ExportToBytes(report)));
        Assert.DoesNotContain("DRAFT", Encoding.UTF8.GetString(new MarkdownExporter().ExportToBytes(report)));
        using var json = JsonDocument.Parse(new JsonExporter().ExportToBytes(report));
        var page = json.RootElement.GetProperty("pages")[0];
        Assert.Equal("DRAFT", page.GetProperty("watermark").GetProperty("text").GetProperty("value").GetString());
        Assert.DoesNotContain("DRAFT", page.GetProperty("primitives").ToString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PlayPage_ContentArea_ClipsAtAsymmetricMargins(double opacity)
    {
        var margins = new Thickness(Unit.FromInch(0.25), Unit.FromInch(0.5), Unit.FromInch(0.125), Unit.FromInch(0.25));
        var setup = new PageSetup(Paper, Margins: margins) { Watermark = new PageWatermark
        {
            Area = WatermarkArea.Content, Image = new WatermarkImage(Logo)
            { Mode = WatermarkImageMode.Tile, Angle = 37, Opacity = opacity }
        } };
        using var raster = new SkiaRenderingContext(96);
        raster.DrawPage(setup, _ => { });
        using var bitmap = SKBitmap.Decode(raster.GetPagePng(0));
        int colored = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y) == SKColors.White) continue;
                Assert.InRange(x, 24, 83);
                Assert.InRange(y, 48, 167);
                colored++;
            }
        }
        Assert.Equal(opacity > 0, colored > 0);
    }
}
