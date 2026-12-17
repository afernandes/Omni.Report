using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Output.Pdf;
using Reporting.Rendering.Skia;
using Reporting.Serialization;

namespace Reporting.Samples.CodeFirst.Reports.RichText;

public sealed record RichTextExample(string Number, string Slug, string Title, string Source, Func<Report> Build)
{
    public static IReadOnlyList<RichTextExample> All { get; } =
    [
        new("32", "rich-receipt", "Rich receipt", Sample32_RichReceipt.SourceName, Sample32_RichReceipt.Build),
        new("33", "rich-contract", "Rich contract", Sample33_RichContract.SourceName, Sample33_RichContract.Build),
        new("34", "rich-tablix", "Rich Tablix", Sample34_RichTablix.SourceName, Sample34_RichTablix.Build)
    ];

    public static async Task RunAsync(string directory, string selection = "rich-text")
    {
        Directory.CreateDirectory(directory);
        using var surface = new SkiaRenderingContext();
        foreach (var example in All.Where(e => selection == "rich-text" || selection == e.Number))
        {
            var report = example.Build();
            var path = Path.Combine(directory, $"{example.Number}-{example.Slug}");
            var serializer = new OmniPackageSerializer();
            var package = serializer.SaveToBytes(report.Definition);
            await File.WriteAllBytesAsync(path + ".omnireport", package);
            var document = await new ReportPaginator().PaginateAsync(new PaginationRequest
            {
                Definition = serializer.LoadFromBytes(package),
                DataSources = report.DataSources,
                Measurer = surface
            });
            Export(document, path);
            if (example.Source == Sample32_RichReceipt.SourceName)
                Export(Sample32_RichReceipt.Record(surface), path + "-canvas");
        }
    }

    private static void Export(RenderedReport document, string path)
    {
        RenderedReportFile.Save(document, path + ".repdoc");
        new SkiaPdfExporter().ExportToFile(document, path + ".pdf");
        new ExcelExporter().ExportToFile(document, path + ".xlsx");
        Console.WriteLine($"{path} ({document.PageCount} pages)");
    }
}
