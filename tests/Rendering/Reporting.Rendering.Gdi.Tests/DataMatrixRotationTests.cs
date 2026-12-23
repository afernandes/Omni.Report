using Reporting.Barcode;
using Reporting.CodeFirst;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

public sealed class DataMatrixRotationTests
{
    [Fact]
    public async Task PaginateAsync_BoundContent_PreservesLeadingZerosAcrossOutputs()
    {
        var report = ReportBuilder.Create("Data Matrix")
            .Page(p => p.CustomPaper("Sheet", 200, 200).Margins(0))
            .DataSource("Items", new[] { new { Code = "0012" } }).DetailDataSet("Items")
            .Detail(d =>
            {
                d.Height(195);
                for (int index = 0; index < 4; index++)
                {
                    d.DataMatrix("'unused'", Elements.BarcodeMatrixShape.Rectangle, 18, 8)
                        .Bounds(10 + index % 2 * 100, 10 + index / 2 * 100, 80, 80)
                        .Angle(index * 90).Bind("Expression", "Fields.Code");
                }
            }).Build();
        var document = await report.PaginateAsync();
        var original = Assert.Single(document.Pages);
        var symbol = DataMatrixEncoder.Encode("0012", new() { Shape = DataMatrixShape.Rectangle });
        Assert.Equal(symbol.Bars.Count * 4, original.Primitives.OfType<DrawRectanglePrimitive>().Count());
        using var file = new MemoryStream();
        RenderedReportFile.Save(document, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        var page = package.GetPage(0);
        Assert.Equal(original.Primitives, page.Primitives);
        if (Environment.GetEnvironmentVariable("OMNIREPORT_DATAMATRIX_DIR") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        var prefix = Path.Combine(directory, "Matrix");
        File.WriteAllBytes(prefix + ".repdoc", file.ToArray());
        File.WriteAllText(prefix + ".svg", new SvgExporter().RenderPage(page).SvgMarkup);
        File.WriteAllBytes(prefix + ".pdf", new SkiaPdfExporter().ExportToBytes(document));
    }

    [Fact]
    public void PlayPage_RectangularMatrix_PreservesVectorRunsAtEveryQuarterTurn()
    {
        var symbol = DataMatrixEncoder.Encode("A12", new() { Shape = DataMatrixShape.Rectangle });
        using var metrics = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(metrics);
        recorder.DrawPage(PageSetup.A4Portrait, page =>
        {
            for (int index = 0; index < 4; index++)
            {
                page.DataMatrix("A12", b => b.At(10 + index % 2 * 100, 10 + index / 2 * 100)
                    .Size(80, 80).Angle(index * 90), new() { Shape = DataMatrixShape.Rectangle });
            }
        });
        using var file = new MemoryStream();
        RenderedReportFile.Save(recorder.ToRenderedReport(), file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        var page = package.GetPage(0);
        Assert.Equal(symbol.Bars.Count * 4, page.Primitives.OfType<DrawRectanglePrimitive>().Count());
        if (Environment.GetEnvironmentVariable("OMNIREPORT_DATAMATRIX_DIR") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        using var skia = new SkiaRenderingContext(127);
        using var gdi = new GdiRenderingContext(127);
        RenderedReportPlayer.PlayPage(page, skia);
        RenderedReportPlayer.PlayPage(page, gdi);
        File.WriteAllBytes(Path.Combine(directory, "canvas-skia.png"), skia.GetPagePng(0));
        Assert.Single(gdi.Pages).Save(Path.Combine(directory, "canvas-gdi.png"), System.Drawing.Imaging.ImageFormat.Png);
    }
}
