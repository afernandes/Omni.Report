using System.Drawing.Imaging;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

public sealed class OutputFidelityTests
{
    private const int Dpi = 254;

    [Fact]
    public async Task Render_ReferenceDocuments_PreservePhysicalDimensions()
    {
        Check(FidelityReports.Label(), 100, 75);
        Check(await FidelityReports.Dashboard(), 100, 100);
        Check(FidelityReports.Receipt(false), 80, 30);
        Check(FidelityReports.Receipt(true), 80, 5 + 25.4 / 72);
    }

    private static void Check(RenderedReport report, double widthMm, double heightMm)
    {
        Assert.Empty(report.Diagnostics);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        var page = package.GetPage(0);
        using var direct = new SkiaRenderingContext(Dpi);
        RenderedReportPlayer.Play(report, direct);
        report = package.Materialize();
        Assert.Single(report.Pages);
        using var gdi = new GdiRenderingContext(Dpi);
        using var skia = new SkiaRenderingContext(Dpi);
        RenderedReportPlayer.Play(report, gdi);
        RenderedReportPlayer.Play(report, skia);
        var bitmap = Assert.Single(gdi.Pages);
        var png = skia.GetPagePng(0);
        Assert.Equal(direct.GetPagePng(0), png);
        var svg = new SvgExporter().RenderPage(page);
        if (Environment.GetEnvironmentVariable("OMNIREPORT_FIDELITY_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            string prefix = Path.Combine(directory, report.Name);
            bitmap.Save(prefix + ".gdi.png", ImageFormat.Png);
            File.WriteAllBytes(prefix + ".skia.png", png);
            File.WriteAllText(prefix + ".svg", svg.SvgMarkup);
            new SkiaPdfExporter().ExportToFile(report, prefix + ".pdf");
        }

        using var raster = SkiaSharp.SKBitmap.Decode(png);
        Assert.InRange(Math.Abs(widthMm * 10 - bitmap.Width), 0, 1.1);
        Assert.InRange(Math.Abs(heightMm * 10 - bitmap.Height), 0, 1.1);
        Assert.Equal(bitmap.Width, raster.Width);
        Assert.Equal(bitmap.Height, raster.Height);
        Assert.InRange(Math.Abs(widthMm - svg.WidthPt * 25.4 / 72), 0, 0.05);
        Assert.InRange(Math.Abs(heightMm - svg.HeightPt * 25.4 / 72), 0, 0.05);
    }
}
