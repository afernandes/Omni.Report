using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Serialization;

namespace Reporting.Samples.CodeFirst.Reports.OrderScripts;

public static class OrderScriptExample
{
    /// <summary>Writes a package and renders its reopened definition against the sample's live data.</summary>
    public static async Task RunAsync(string directory, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(directory);
        var report = Sample28_OrderScripts.Build();
        var serializer = new RepxSerializer();
        var path = Path.Combine(directory, "28-order-scripts.repx");
        serializer.SaveToFile(report.Definition, path);
        path = Path.Combine(directory, "28-order-scripts.omnireport");
        report.Definition.SaveReport(path);
        report.Definition.SaveReport(path + ".json");
        var reopened = ReportFormats.Open(path);

        // Trust originates in the code-owned template, never in the file we just read.
        var host = new OrderScriptExecutionHost(() => true, report.Definition);
        using var scripts = host.Open(reopened, cancellationToken);
        var request = new PaginationRequest
        {
            Definition = reopened,
            DataSources = report.DataSources,
            ReportScriptResolver = scripts.Invoke
        };
        var rendered = await new ReportPaginator().PaginateAsync(request, cancellationToken);
        var pdf = Path.Combine(directory, "28-order-scripts.pdf");
        new SkiaPdfExporter(new PdfExportOptions { Title = reopened.Name }).ExportToFile(rendered, pdf);
        Console.WriteLine($"Sample 28: {path} and {pdf} ({rendered.Pages.Count} page(s)).");
    }
}
