using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Rendering.Skia;

namespace Reporting.Samples.CodeFirst.Reports;

internal static class PdfArchiveExamples
{
    public static async Task GenerateAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var options = new PdfOptionsBuilder().Profile(PdfProfile.PdfA2b).Metadata(author: "Omni.Report").Build();
        var exporter = new SkiaPdfExporter(options);
        using var metrics = new SkiaRenderingContext();
        var shipping = new Sample40_Shipping();
        var sales = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var labels = shipping.Record(metrics);
        Save("sales", sales);
        Save("watermark", await Sample26_WatermarkedInvoice.BuildCopies().PaginateAsync());
        Save("receipt", await Sample32_RichReceipt.Build().PaginateAsync());
        Save("links", await Sample33_RichContract.Build().PaginateAsync());
        Save("matrix", await Sample34_RichTablix.Build().PaginateAsync());
        var shipment = await shipping.Build().PaginateAsync();
        Save("shipping", shipment);
        Save("canvas", labels);

        using (var output = File.Create(Path.Combine(directory, "direct.pdf")))
        using (var canvas = options.CreateCanvasContext(output, "Shipping", leaveOpen: true))
        {
            foreach (var page in labels.Pages) RenderedReportPlayer.PlayPage(page, canvas);
        }

        var path = Path.Combine(directory, "shipping.repdoc");
        RenderedReportFile.Save(shipment, path);
        using var package = RenderedReportFile.OpenPackage(path, new RepDocLimits { MaxMaterializedBytes = 1 });
        using (var output = File.Create(Path.Combine(directory, "selected.pdf")))
        {
            await ((IReportExporter)exporter).ExportAsync(package, output, PageRange.Parse("2-3"));
        }
        using var standard = File.Create(Path.Combine(directory, "standard.pdf"));
        new SkiaPdfExporter().Export(sales, standard);

        void Save(string name, RenderedReport report)
        {
            using var output = File.Create(Path.Combine(directory, name + ".pdf"));
            exporter.Export(report, output);
        }
    }
}
