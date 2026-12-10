using System.Runtime.Versioning;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

[SupportedOSPlatform("windows")]
public sealed class WatermarkGraphicsTests
{
    [Theory]
    [InlineData(WatermarkLayer.Background)]
    [InlineData(WatermarkLayer.Foreground)]
    public void EndPage_TiledLogo_ComposesOnceAcrossThePage(WatermarkLayer layer)
    {
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");
        var setup = new PageSetup(new PaperSize("Proof", Unit.FromInch(1), Unit.FromInch(1))) { Watermark = new()
        {
            Image = new WatermarkImage(png) { Mode = WatermarkImageMode.Tile, Opacity = 0.5, Layer = layer }
        } };
        using var renderer = new GdiRenderingContext(96);
        renderer.BeginPage(setup);
        renderer.DrawRectangle(new Rectangle(Unit.Zero, Unit.Zero, Unit.FromInch(0.5), Unit.FromInch(0.5)),
            null, new BrushStyle(Color.Blue));
        renderer.EndPage();
        var page = Assert.Single(renderer.Pages);
        var onPaper = page.GetPixel(89, 89);
        Assert.InRange(onPaper.G, (byte)188, (byte)194);
        var overContent = page.GetPixel(9, 9);
        if (layer == WatermarkLayer.Background) Assert.Equal(0, overContent.R);
        else Assert.InRange(overContent.R, (byte)61, (byte)67);
    }
}
