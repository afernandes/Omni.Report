using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using Reporting.Serialization;

namespace Reporting.Samples.CodeFirst.Reports;

internal static class PageFormExample
{
    internal static async Task RunAsync(string number, string directory)
    {
        Directory.CreateDirectory(directory);
        bool calibration = number == "44";
        var report = calibration ? Sample44_PrintCalibration.Build() : Sample43_DeliveryForms.Build();
        string name = calibration ? "calibration" : "delivery";
        var definition = new OmniPackageSerializer().SaveToBytes(report.Definition);
        await File.WriteAllBytesAsync(Path.Combine(directory, name + ".omnireport"), definition);
        var rendered = await report.PaginateAsync();
        if (calibration)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, "calibration.pdf"),
                new SkiaPdfExporter().ExportToBytes(rendered));
            return;
        }

        using var metrics = new SkiaRenderingContext();
        await SaveAsync(directory, "delivery", rendered);
        await SaveAsync(directory, "delivery-canvas", Sample43_DeliveryForms.Record(metrics));
    }

    private static async Task SaveAsync(string directory, string name, RenderedReport report)
    {
        var path = Path.Combine(directory, name);
        RenderedReportFile.Save(report, path + ".repdoc");
        using var document = RenderedReportFile.OpenPackage(path + ".repdoc");
        using var pages = document.OpenPages([0]);
        var preview = new SvgExporter().RenderPage(pages[0]);
        await File.WriteAllTextAsync(path + ".svg", preview.SvgMarkup);
        var defaults = new PdfExportOptions();
        await using var digital = File.Create(path + ".pdf");
        await new SkiaPdfExporter(defaults).ExportAsync(document, digital);
        await using var print = File.Create(path + "-preprinted.pdf");
        await new SkiaPdfExporter(defaults.ForPrinting(PaperMode.PreprintedPaper)).ExportAsync(document, print);
    }
}
