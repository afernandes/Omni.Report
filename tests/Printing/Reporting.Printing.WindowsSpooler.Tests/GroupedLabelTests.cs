using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Rendering;
using Reporting.Rendering.Gdi;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Tests;
using Xunit;

namespace Reporting.Printing.WindowsSpooler.Tests;

[Collection("Windows print spooler")]
public sealed class GroupedLabelTests
{
    [Fact]
    public async Task Record_NestedLabels_MatchesCodeFirstModulesAndText()
    {
        using var metrics = new SkiaRenderingContext();
        var code = Assert.Single((await Sample36D_GroupedLabels.Build().PaginateAsync()).Pages);
        var canvas = Assert.Single(Sample36D_GroupedLabels.Record(metrics).Pages);

        static IEnumerable<Geometry.Rectangle> Modules(RenderedPage page) =>
            page.Primitives.OfType<DrawRectanglePrimitive>().Where(p => p.Fill is not null).Select(p => p.Bounds);
        static IEnumerable<(string, Geometry.Rectangle, double)> Text(RenderedPage page) =>
            page.Primitives.OfType<DrawTextPrimitive>().Select(t => (t.Text, t.Bounds, t.Style.Angle));
        Assert.True(Modules(code).Count() > 800);
        Assert.Equal(Modules(code), Modules(canvas));
        Assert.Equal(Text(code), Text(canvas));
        Assert.Equal(code.Primitives.OfType<DrawImagePrimitive>().Select(i => (i.Bounds, i.Angle)),
            canvas.Primitives.OfType<DrawImagePrimitive>().Select(i => (i.Bounds, i.Angle)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlayPage_ReopenedLabels_RendersAllOrientations(bool canvas)
    {
        using var skia = new SkiaRenderingContext(254);
        var report = canvas ? Sample36D_GroupedLabels.Record(skia) : await Sample36D_GroupedLabels.Build().PaginateAsync();
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        var page = package.GetPage(0);
        Assert.Equal(Assert.Single(report.Pages).Primitives, page.Primitives);
        Assert.Equal([0d, 90d, 180d, 270d], page.Primitives.OfType<DrawImagePrimitive>().Select(i => i.Angle).ToArray());
        using var gdi = new GdiRenderingContext(254);
        RenderedReportPlayer.PlayPage(page, skia);
        RenderedReportPlayer.PlayPage(page, gdi);
        var bitmap = Assert.Single(gdi.Pages);
        var png = skia.GetPagePng(0);
        using var image = SkiaSharp.SKBitmap.Decode(png);
        Assert.Equal((image.Width, image.Height), (bitmap.Width, bitmap.Height));
        using var pdf = new MemoryStream();
        var exporter = new SkiaPdfExporter(new() { CreationDate = DateTime.UnixEpoch });
        await exporter.ExportAsync(package, pdf);
        var svg = new SvgExporter().RenderPage(page).SvgMarkup;
        var original = Assert.Single(report.Pages);
        Assert.Equal(SvgComparison.Normalize(new SvgExporter().RenderPage(original).SvgMarkup),
            SvgComparison.Normalize(svg));
        Assert.Equal(exporter.ExportToBytes(report), pdf.ToArray());

        using var referenceSkia = new SkiaRenderingContext(254);
        using var referenceGdi = new GdiRenderingContext(254);
        RenderedReportPlayer.PlayPage(original, referenceSkia);
        RenderedReportPlayer.PlayPage(original, referenceGdi);
        Assert.Equal(referenceSkia.GetPagePng(0), png);
        using var expected = new MemoryStream();
        using var actual = new MemoryStream();
        Assert.Single(referenceGdi.Pages).Save(expected, System.Drawing.Imaging.ImageFormat.Png);
        bitmap.Save(actual, System.Drawing.Imaging.ImageFormat.Png);
        Assert.Equal(expected.ToArray(), actual.ToArray());
        using var parsed = UglyToad.PdfPig.PdfDocument.Open(pdf.ToArray());
        var text = parsed.GetPage(1).Text;
        for (int i = 0; i < 4; i++)
        {
            Assert.Contains($"Shelf-{i}", svg);
            Assert.Contains($"Shelf-{i}", text);
        }
        if (Environment.GetEnvironmentVariable("OMNIREPORT_FIDELITY_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            var prefix = Path.Combine(directory, canvas ? "GroupedCanvas" : "GroupedLabels");
            bitmap.Save(prefix + ".gdi.png", System.Drawing.Imaging.ImageFormat.Png);
            File.WriteAllBytes(prefix + ".skia.png", png);
            File.WriteAllText(prefix + ".svg", svg);
            File.WriteAllBytes(prefix + ".pdf", pdf.ToArray());
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PrintPreparedAsync_ReopenedLabels_PrintsOneSheet(bool canvas)
    {
        const string device = "Microsoft Print to PDF";
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == device)) return;
        using var metrics = new SkiaRenderingContext();
        var report = canvas ? Sample36D_GroupedLabels.Record(metrics) : await Sample36D_GroupedLabels.Build().PaginateAsync();
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        var path = Path.Combine(Path.GetTempPath(), $"labels-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintPreparedAsync(package, new PrintOptions(device) { OutputFile = path });
            Assert.True(result.Succeeded, result.ErrorMessage);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            Assert.Equal(1, pdf.NumberOfPages);
            Assert.True(pdf.GetPage(1).Paths.Any(p => p.IsFilled) || pdf.GetPage(1).GetImages().Any());
            if (Environment.GetEnvironmentVariable("OMNIREPORT_FIDELITY_DIR") is { Length: > 0 } directory)
            {
                Directory.CreateDirectory(directory);
                File.Copy(path, Path.Combine(directory, canvas ? "GroupedCanvas.print.pdf" : "GroupedLabels.print.pdf"), true);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
