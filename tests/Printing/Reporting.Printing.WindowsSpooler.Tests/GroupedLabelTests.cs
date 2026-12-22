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
        var original = Assert.Single(report.Pages);
        Assert.Equal(original.Primitives, page.Primitives);
        Assert.Equal([0d, 90d, 180d, 270d], page.Primitives.OfType<DrawImagePrimitive>().Select(i => i.Angle).ToArray());
        using var gdi = new GdiRenderingContext(254);
        RenderedReportPlayer.PlayPage(page, skia);
        // Compare consecutive draws with the same native renderer after font initialization.
        using (var warmup = new GdiRenderingContext(254))
        {
            RenderedReportPlayer.PlayPage(original, warmup);
        }
        RenderedReportPlayer.PlayPage(original, gdi);
        RenderedReportPlayer.PlayPage(page, gdi);
        Assert.Equal(2, gdi.Pages.Count);
        var bitmap = gdi.Pages[1];
        var png = skia.GetPagePng(0);
        using var image = SkiaSharp.SKBitmap.Decode(png);
        Assert.Equal((image.Width, image.Height), (bitmap.Width, bitmap.Height));
        using var pdf = new MemoryStream();
        var exporter = new SkiaPdfExporter(new() { CreationDate = DateTime.UnixEpoch });
        await exporter.ExportAsync(package, pdf);
        var svg = new SvgExporter().RenderPage(page).SvgMarkup;
        Assert.Equal(SvgComparison.Normalize(new SvgExporter().RenderPage(original).SvgMarkup),
            SvgComparison.Normalize(svg));
        Assert.Equal(exporter.ExportToBytes(report), pdf.ToArray());

        using var referenceSkia = new SkiaRenderingContext(254);
        RenderedReportPlayer.PlayPage(original, referenceSkia);
        Assert.Equal(referenceSkia.GetPagePng(0), png);
        using var expected = new MemoryStream();
        using var actual = new MemoryStream();
        gdi.Pages[0].Save(expected, System.Drawing.Imaging.ImageFormat.Png);
        bitmap.Save(actual, System.Drawing.Imaging.ImageFormat.Png);
        using var before = SkiaSharp.SKBitmap.Decode(expected.ToArray());
        using var after = SkiaSharp.SKBitmap.Decode(actual.ToArray());
        Assert.Equal((before.Width, before.Height), (after.Width, after.Height));
        Assert.True(before.GetPixelSpan().SequenceEqual(after.GetPixelSpan()), "GDI pixels changed after reopening.");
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
