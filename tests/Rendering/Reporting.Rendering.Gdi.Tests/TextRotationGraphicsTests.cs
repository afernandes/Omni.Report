using System.Runtime.Versioning;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

[SupportedOSPlatform("windows")]
public sealed class TextRotationGraphicsTests
{
    [Theory]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    [InlineData(35.5)]
    [InlineData(135)]
    public void DrawText_Rotation_ClipsToPhysicalBoxAndRestoresGraphics(double angle)
    {
        using var renderer = new GdiRenderingContext(100);
        renderer.BeginPage(new PageSetup(new PaperSize("Test", Unit.FromInch(2), Unit.FromInch(2))));
        var box = new Rectangle(new(200), new(200), new(400), new(1100));
        var style = TextStyle.Default with { Angle = angle };
        var measured = renderer.Measure("Caption", TextStyle.Default);
        Assert.Equal(style.PhysicalSize(measured),
            renderer.Measure("Caption", style));
        renderer.DrawText("WRAP THIS LONG TEXT INSIDE THE FRAME", box, style);
        renderer.DrawText("OK", new Rectangle(new(1000), new(1500), new(800), new(400)), TextStyle.Default);
        renderer.EndPage();
        var page = Assert.Single(renderer.Pages);
        int rotated = 0, normal = 0;
        for (int y = 0; y < page.Height; y++)
        {
            for (int x = 0; x < page.Width; x++)
            {
                var pixel = page.GetPixel(x, y);
                if (pixel.A == 0 || pixel.R > 200) continue;
                if (x >= 99 && y >= 149)
                {
                    normal++;
                    continue;
                }
                Assert.InRange(x, 19, 60);
                Assert.InRange(y, 19, 130);
                rotated++;
            }
        }
        Assert.True(rotated > 0 && normal > 0);
    }
}
