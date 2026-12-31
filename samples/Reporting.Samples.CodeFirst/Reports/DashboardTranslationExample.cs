using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Output.Pdf;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Shares an editable workbook between a report template and an independent Canvas drawing.</summary>
internal static class DashboardTranslationExample
{
    internal static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var adapter = new ExcelTranslationWorkbook();
        var source = Sample42_LocalizedDashboard.Build();
        var original = source.TemplateDefinition.GetTranslationCatalog();
        var french = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "SampleData", "translations.fr.json"));
        var catalog = original.ReviewJson(french).Apply();
        var workbook = adapter.Export(catalog, "fr");
        await File.WriteAllBytesAsync(Path.Combine(directory, "translations.fr.xlsx"), workbook);
        await File.WriteAllBytesAsync(Path.Combine(directory, "translations.all.xlsx"), adapter.Export(catalog));

        var rows = adapter.Read(workbook);
        var language = new ReportLanguage("fr");
        var report = source.WithTranslations(rows, row => row.Status == TranslationStatus.New).WithLanguage(language);
        var pdf = new SkiaPdfExporter();
        var pages = await report.PaginateAsync();
        await File.WriteAllBytesAsync(Path.Combine(directory, "dashboard.fr.pdf"), pdf.ExportToBytes(pages));

        var canvas = new TranslationCatalog([new TranslationSource("sales.Title", "Monthly sales")]);
        var accepted = canvas.ReviewRows(rows).Apply();
        var messages = language.Bind(accepted.Entries);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.Text(messages, "sales.Title", "Monthly sales", text => text.At(15, 15).Size(160, 12)));
        var drawing = recorder.ToLocalizedReport(messages);
        await File.WriteAllBytesAsync(Path.Combine(directory, "canvas.fr.pdf"), pdf.ExportToBytes(drawing));
    }
}
