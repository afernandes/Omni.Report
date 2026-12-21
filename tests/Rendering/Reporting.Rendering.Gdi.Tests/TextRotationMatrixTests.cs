using System.Xml.Linq;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

public sealed class TextRotationMatrixTests
{
    private const int Dpi = 200;
    private const int Pitch = 120;
    private const int Edge = 100;

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void FormattedText_QuarterTurns_RotatesInkInBothBackends(int angle)
    {
        using var skia = new SkiaRenderingContext(Dpi);
        using var gdi = new GdiRenderingContext(Dpi);
        var setup = new PageSetup(new PaperSize("Card", new Unit(1600), new Unit(1600)));
        foreach (var context in new IRenderingContext[] { skia, gdi })
        {
            context.DrawPage(setup, page => page.FormattedText(t => t.At(5, 5).Size(30, 30).Angle(angle)
                .Literal("A", r => r.Bold()).Literal("B", r => r.Underline())));
        }

        using var image = SkiaSharp.SKBitmap.Decode(skia.GetPagePng(0));
        var bitmap = Assert.Single(gdi.Pages);
        Verify((x, y) => image.GetPixel(x, y).Red < 150);
        Verify((x, y) => bitmap.GetPixel(x, y).R < 150);

        void Verify(Func<int, int, bool> hasInk)
        {
            int count = 0;
            for (int y = 0; y < 320; y++)
            {
                for (int x = 0; x < 320; x++)
                {
                    if (!hasInk(x, y)) continue;
                    Assert.Equal(angle is 90 or 180, x > 157);
                    Assert.Equal(angle is 180 or 270, y > 157);
                    count++;
                }
            }
            Assert.True(count > 20);
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(35.5)]
    [InlineData(89.9)]
    [InlineData(90.1)]
    [InlineData(135)]
    [InlineData(225)]
    [InlineData(315)]
    public void DrawText_ObliqueCaption_StaysCenteredAndRespectsOuterClip(double angle)
    {
        using var skia = new SkiaRenderingContext(Dpi);
        using var gdi = new GdiRenderingContext(Dpi);
        var setup = new PageSetup(new PaperSize("Card", new Unit(1200), new Unit(900)));
        var box = new Rectangle(new(100), new(150), new(1000), new(600));
        var style = new TextStyle(new Font("Arial", 10), Color.Black,
            HorizontalAlignment.Center, VerticalAlignment.Middle)
        { Angle = angle };
        foreach (var context in new IRenderingContext[] { skia, gdi })
        {
            context.BeginPage(setup);
            context.PushClip(new Rectangle(new(100), new(100), new(500), new(700)), Unit.Zero);
            context.DrawText("ABC", box, style);
            context.PopClip();
            context.EndPage();
        }

        using var image = SkiaSharp.SKBitmap.Decode(skia.GetPagePng(0));
        var bitmap = Assert.Single(gdi.Pages);
        Verify((x, y) => image.GetPixel(x, y).Red < 150);
        Verify((x, y) => bitmap.GetPixel(x, y).R < 150);

        static void Verify(Func<int, int, bool> dark)
        {
            int count = 0;
            for (int x = 0; x < 240; x++)
            {
                for (int y = 0; y < 180; y++)
                {
                    if (!dark(x, y)) continue;
                    Assert.InRange(x, 83, 119);
                    Assert.InRange(y, 53, 127);
                    count++;
                }
            }
            Assert.True(count > 50);
        }
    }

    [Fact]
    public void PlayPage_AllQuarterTurnsAndAlignments_PreserveInkPositionAndOrientation()
    {
        using var source = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        source.BeginPage(new PageSetup(new PaperSize("Rotation", new Unit(2400), new Unit(5400))));
        for (int row = 0; row < 9; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                var bounds = new Rectangle(new Unit(50 + column * 600), new Unit(50 + row * 600), new Unit(500), new Unit(500));
                var style = new TextStyle(new Font("Arial", 10), Color.Black,
                    new[] { HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right }[row % 3],
                    new[] { VerticalAlignment.Top, VerticalAlignment.Middle, VerticalAlignment.Bottom }[row / 3])
                {
                    Angle = column * 90
                };
                source.DrawText("ABC", bounds, style);
            }
        }
        source.EndPage();
        var report = source.ToRenderedReport("Rotation");
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        var page = package.GetPage(0);
        using var skia = new SkiaRenderingContext(Dpi);
        using var gdi = new GdiRenderingContext(Dpi);
        RenderedReportPlayer.PlayPage(page, skia);
        RenderedReportPlayer.PlayPage(page, gdi);
        using var image = SkiaSharp.SKBitmap.Decode(skia.GetPagePng(0));
        var bitmap = Assert.Single(gdi.Pages);
        var svg = new SvgExporter().RenderPage(page).SvgMarkup;
        AssertVectorText(svg);
        if (Environment.GetEnvironmentVariable("OMNIREPORT_FIDELITY_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            var prefix = Path.Combine(directory, "Rotation");
            bitmap.Save(prefix + ".gdi.png", System.Drawing.Imaging.ImageFormat.Png);
            File.WriteAllBytes(prefix + ".skia.png", skia.GetPagePng(0));
            File.WriteAllText(prefix + ".svg", svg);
            new SkiaPdfExporter().ExportToFile(report, prefix + ".pdf");
        }
        for (int row = 0; row < 9; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                var first = Ink(row, column, (x, y) => image.GetPixel(x, y).Red < 150);
                var second = Ink(row, column, (x, y) => bitmap.GetPixel(x, y).R < 150);
                Assert.InRange(Math.Abs(first.X - second.X), 0, 5);
                Assert.InRange(Math.Abs(first.Y - second.Y), 0, 5);
            }
        }
    }

    private static void AssertVectorText(string markup)
    {
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(markup);
        Assert.Empty(document.Descendants(ns + "image"));
        var labels = document.Descendants(ns + "text").ToArray();
        Assert.Equal(36, labels.Length);
        string[] matrices = ["", "matrix(0 1 -1 0 ", "matrix(-1 0 0 -1 ", "matrix(0 -1 1 0 "];
        for (int index = 0; index < labels.Length; index++)
        {
            var label = labels[index];
            Assert.Equal("ABC", label.Value);
            int turn = index % 4;
            var transform = label.Attribute("transform");
            if (turn == 0)
            {
                Assert.Null(transform);
                continue;
            }
            Assert.StartsWith(matrices[turn], transform?.Value);
            Assert.Contains(label.Ancestors(), ancestor => ancestor.Attribute("clip-path") != null);
        }
    }

    private static (int X, int Y) Ink(int row, int column, Func<int, int, bool> dark)
    {
        int left = Edge, top = Edge, right = -1, bottom = -1;
        for (int y = -8; y < Edge + 8; y++)
        {
            for (int x = -8; x < Edge + 8; x++)
            {
                if (!dark(column * Pitch + 10 + x, row * Pitch + 10 + y)) continue;
                var (u, v) = column switch
                {
                    1 => (y, Edge - 1 - x),
                    2 => (Edge - 1 - x, Edge - 1 - y),
                    3 => (Edge - 1 - y, x),
                    _ => (x, y)
                };
                left = Math.Min(left, u);
                top = Math.Min(top, v);
                right = Math.Max(right, u);
                bottom = Math.Max(bottom, v);
            }
        }
        Assert.InRange(right - left, 49, 64);
        Assert.InRange(bottom - top, 14, 25);
        Assert.InRange(left, 0, Edge - 1);
        Assert.InRange(top, 0, Edge - 1);
        Assert.InRange(right, 0, Edge - 1);
        Assert.InRange(bottom, 0, Edge - 1);
        int centerX = (left + right) / 2, centerY = (top + bottom) / 2;
        Assert.InRange(Math.Abs(centerX - (28 + row % 3 * 22)), 0, 6);
        Assert.InRange(Math.Abs(centerY - (15 + row / 3 * 35)), 0, 6);
        return (centerX, centerY);
    }
}
