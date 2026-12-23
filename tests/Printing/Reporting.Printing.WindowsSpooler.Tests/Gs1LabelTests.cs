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
public sealed class Gs1LabelTests
{
    [Theory]
    [InlineData("37")]
    [InlineData("38")]
    [InlineData("39")]
    public async Task Record_SerializedLabels_MatchCodeFirstAndPrint(string number)
    {
        var example = Gs1LabelExample.All.Single(e => e.Number == number);
        using var metrics = new SkiaRenderingContext();
        var code = await example.Build().PaginateAsync();
        var canvas = example.Record(metrics);
        Assert.Equal(3, code.Pages.Count);
        Assert.Equal(code.Pages.Count, canvas.Pages.Count);
        foreach (var (left, right) in code.Pages.Zip(canvas.Pages))
        {
            Assert.Equal(Modules(left), Modules(right));
            Assert.Equal(Text(left), Text(right));
        }

        await VerifyAsync(code, number + "-code");
        await VerifyAsync(canvas, number + "-canvas");

        static IEnumerable<Geometry.Rectangle> Modules(RenderedPage page) =>
            page.Primitives.OfType<DrawRectanglePrimitive>().Where(p => p.Fill is not null).Select(p => p.Bounds);
        static IEnumerable<string> Text(RenderedPage page) =>
            page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text);
    }

    private static async Task VerifyAsync(RenderedReport report, string name)
    {
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        for (int i = 0; i < report.Pages.Count; i++)
            Assert.Equal(report.Pages[i].Primitives, package.GetPage(i).Primitives);

        string? prefix = null;
        if (Environment.GetEnvironmentVariable("OMNIREPORT_DATAMATRIX_DIR") is { Length: > 0 } root)
        {
            prefix = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "labels")).FullName, name);
            var page = package.GetPage(0);
            File.WriteAllText(prefix + ".svg", new SvgExporter().RenderPage(page).SvgMarkup);
            await using var pdfStream = File.Create(prefix + ".pdf");
            await new SkiaPdfExporter().ExportAsync(package, pdfStream);
            foreach (var dpi in new[] { 203, 300, 600 })
            {
                using var skia = new SkiaRenderingContext(dpi);
                using var gdi = new GdiRenderingContext(dpi);
                RenderedReportPlayer.PlayPage(page, skia);
                RenderedReportPlayer.PlayPage(page, gdi);
                File.WriteAllBytes($"{prefix}-{dpi}-skia.png", skia.GetPagePng(0));
                gdi.Pages[0].Save($"{prefix}-{dpi}-gdi.png", System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        const string device = "Microsoft Print to PDF";
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == device)) return;
        var path = Path.Combine(Path.GetTempPath(), $"labels-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintPreparedAsync(package, new PrintOptions(device) { OutputFile = path });
            Assert.True(result.Succeeded, result.ErrorMessage);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            Assert.Equal(3, pdf.NumberOfPages);
            Assert.True(pdf.GetPage(1).Paths.Any(p => p.IsFilled) || pdf.GetPage(1).GetImages().Any());
            if (prefix is not null) File.Copy(path, prefix + ".print.pdf", true);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
