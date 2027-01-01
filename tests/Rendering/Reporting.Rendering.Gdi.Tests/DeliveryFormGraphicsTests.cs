using System.Runtime.Versioning;
using Reporting.Layout;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using SkiaSharp;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

[SupportedOSPlatform("windows")]
public sealed class DeliveryFormGraphicsTests
{
    [Fact]
    public void Render_LandscapeArtwork_AlignsHeaderAcrossSvgSkiaAndGdi()
    {
        var setup = PhysicalPageSetup.A4Portrait with
        {
            Orientation = Orientation.Landscape,
            Form = new PageForm(DeliveryFormArtwork.Create()) { Destinations = PageFormDestination.Digital }
        };
        var page = new RenderedPage(1, setup, default);
        var svg = new SvgExporter().RenderPage(page);
        Assert.Contains("<image", svg.SvgMarkup);
        Assert.InRange(Math.Abs(svg.WidthPt * 25.4 / 72 - 297), 0, .1);
        Assert.InRange(Math.Abs(svg.HeightPt * 25.4 / 72 - 210), 0, .1);

        // At 127 dpi the top-left corner of the header is (75, 60) pixels.
        using var skia = new SkiaRenderingContext(127);
        using var gdi = new GdiRenderingContext(127);
        RenderedReportPlayer.PlayPage(page, skia);
        RenderedReportPlayer.PlayPage(page, gdi);
        using var png = SKBitmap.Decode(Assert.Single(skia.Pages).PngBytes);
        var bitmap = Assert.Single(gdi.Pages);
        AssertHeader((x, y) => png.GetPixel(x, y).Red);
        AssertHeader((x, y) => bitmap.GetPixel(x, y).R);
    }

    private static void AssertHeader(Func<int, int, byte> red)
    {
        int left = Enumerable.Range(0, 100).First(x => red(x, 80) < 100);
        int top = Enumerable.Range(0, 100).First(y => red(90, y) < 100);
        Assert.InRange(left, 74, 76);
        Assert.InRange(top, 59, 61);
    }
}
