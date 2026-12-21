using Reporting.Barcode;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

public sealed class SymbolRotationTests
{
    [Fact]
    public void PlayPage_RotatedSymbols_PreservesOrientationAndVectorModules()
    {
        using var metrics = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(metrics);
        using var logo = new SkiaSharp.SKBitmap(32, 16);
        logo.Erase(SkiaSharp.SKColors.Blue);
        logo.Erase(SkiaSharp.SKColors.Red, new SkiaSharp.SKRectI(0, 0, 16, 16));
        using var png = logo.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        recorder.DrawPage(PageSetup.A4Portrait, page =>
        {
            for (int index = 0; index < 4; index++)
            {
                int angle = index * 90;
                int x = 10 + index % 2 * 98;
                int y = 10 + index / 2 * 110;
                bool vertical = angle is 90 or 270;
                var linear = Barcode1DEncoder.Encode(BarcodeSymbology.Code128, $"OMNI{index}");
                var qr = QrEncoder.ToGeometry(QrEncoder.EncodeUtf8($"Shelf-{index}"));
                page.Barcode(linear.NormalizedBars(), b => b.At(x, y)
                    .Size(vertical ? 22 : 78, vertical ? 78 : 22).Angle(angle));
                page.QrCode(qr.NormalizedBars(), b => b.At(x + 40, y + 36).Size(44, 38).Angle(angle));
                page.Image(png.ToArray(), b => b.At(x + 8, y + 82).Size(20, 20).Angle(angle));
            }
        });
        var document = recorder.ToRenderedReport();
        using var file = new MemoryStream();
        RenderedReportFile.Save(document, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        var page = package.GetPage(0);
        Assert.Equal([0d, 90d, 180d, 270d], page.Primitives.OfType<DrawImagePrimitive>().Select(i => i.Angle).ToArray());
        Assert.True(page.Primitives.OfType<DrawRectanglePrimitive>().Count() > 800);
        using var skia = new SkiaRenderingContext(254);
        using var gdi = new GdiRenderingContext(254);
        RenderedReportPlayer.PlayPage(page, skia);
        RenderedReportPlayer.PlayPage(page, gdi);
        using var image = SkiaSharp.SKBitmap.Decode(skia.GetPagePng(0));
        var bitmap = Assert.Single(gdi.Pages);
        for (int index = 0; index < 4; index++)
        {
            int x = 280 + index % 2 * 980;
            int y = 1020 + index / 2 * 1100;
            int dx = index switch { 0 => -50, 2 => 50, _ => 0 };
            int dy = index switch { 1 => -50, 3 => 50, _ => 0 };
            Assert.Equal(SkiaSharp.SKColors.Red, image.GetPixel(x + dx, y + dy));
            Assert.Equal(SkiaSharp.SKColors.Blue, image.GetPixel(x - dx, y - dy));
            Assert.True(bitmap.GetPixel(x + dx, y + dy) is { R: > 240, B: < 15 });
            Assert.True(bitmap.GetPixel(x - dx, y - dy) is { B: > 240, R: < 15 });
        }
        if (Environment.GetEnvironmentVariable("OMNIREPORT_FIDELITY_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            var prefix = Path.Combine(directory, "Symbols");
            bitmap.Save(prefix + ".gdi.png", System.Drawing.Imaging.ImageFormat.Png);
            File.WriteAllBytes(prefix + ".skia.png", skia.GetPagePng(0));
            File.WriteAllText(prefix + ".svg", new SvgExporter().RenderPage(page).SvgMarkup);
            using var copy = new MemoryStream(file.ToArray());
            File.WriteAllBytes(prefix + ".pdf", new SkiaPdfExporter().ExportToBytes(RenderedReportFile.Load(copy)));
        }
    }
}
