using System.Runtime.Versioning;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

[SupportedOSPlatform("windows")]
public sealed class ColorOutputTests
{
    [Fact]
    public void DrawRectangle_TranslucentRed_CompositesOverWhite()
    {
        using var renderer = new GdiRenderingContext();
        var box = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(40), Unit.FromMm(40));
        renderer.BeginPage(PageSetup.A4Portrait);
        renderer.DrawRectangle(box, null, BrushStyle.White);
        renderer.DrawRectangle(box, null, new BrushStyle(Color.FromHex("#80FF0000")));
        renderer.EndPage();
        var pixel = Assert.Single(renderer.Pages).GetPixel(20, 20);
        Assert.Equal(255, pixel.R);
        Assert.InRange((int)pixel.G, 126, 128);
        Assert.Equal(pixel.G, pixel.B);
    }

    [Theory]
    [InlineData(BackgroundGradientType.Angled, 90, 65, 190)]
    [InlineData(BackgroundGradientType.Split, 90, 0, 255)]
    [InlineData(BackgroundGradientType.Reflected, 90, 130, 130)]
    public void DrawRectangle_VerticalFill_MatchesExpectedStops(BackgroundGradientType type, int angle, int first, int last)
    {
        using var renderer = new GdiRenderingContext(100);
        renderer.BeginPage(PageSetup.A4Portrait);
        var bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(50.8), Unit.FromMm(25.4));
        renderer.DrawRectangle(bounds, null, new BrushStyle(Color.Black, Color.White, type, angle));
        renderer.EndPage();
        var bitmap = Assert.Single(renderer.Pages);
        Assert.InRange((int)bitmap.GetPixel(50, 25).R, first - 8, first + 8);
        Assert.InRange((int)bitmap.GetPixel(50, 75).R, last - 8, last + 8);
    }
}
