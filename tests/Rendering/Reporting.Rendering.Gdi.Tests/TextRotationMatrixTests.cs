using System.Xml.Linq;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

public sealed class TextRotationMatrixTests
{
    private const int Dpi = 200;
    private const int Pitch = 120;
    private const int Edge = 100;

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
