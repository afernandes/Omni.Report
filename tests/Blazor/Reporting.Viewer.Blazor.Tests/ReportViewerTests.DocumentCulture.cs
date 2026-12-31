using System.Globalization;
using System.IO.Compression;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task OpenPackage_TranslatedCanvas_UsesRecordedCultureForViewingAndPrinting()
    {
        var messages = new ReportLanguage("pt-BR", "de-DE").Bind(
            [new ReportTranslation("pt", "heading", "Invoice", "Fatura")]);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.Text(messages, "heading", "Invoice", text => text.At(15, 15).Size(90, 12)));
        var drawing = recorder.ToLocalizedReport(messages);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(drawing, stream);
        stream.Position = 0;
        using var reader = RenderedReportFile.OpenPackage(stream);
        var printer = new RecordingReportPrinter();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, reader).Add(v => v.Printer, printer));
        Assert.Equal("pt-BR · de-DE", viewer.Find(".document-culture").TextContent.Trim());
        Assert.Empty(viewer.FindAll(".report-language"));
        viewer.WaitForAssertion(() => Assert.Contains("Fatura", viewer.Find(".page-svg").TextContent));
        await viewer.Find("button[title=Print]").ClickAsync(new MouseEventArgs());
        Assert.Equal(drawing.Globalization, printer.Document!.Globalization);
        Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);
    }

    [Fact]
    public void OpenPackage_InvalidCulture_RejectsMetadataBeforeReadingPages()
    {
        var report = BuildSampleReport() with { Globalization = new("pt-BR", "en-US") };
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("manifest.json")!;
            string json;
            using (var reader = new StreamReader(entry.Open())) json = reader.ReadToEnd();
            Assert.Contains("pt-BR", json);
            using var output = entry.Open();
            output.SetLength(0);
            using var writer = new StreamWriter(output);
            writer.Write(json.Replace("pt-BR", "bad culture", StringComparison.Ordinal));
        }
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(stream));
    }
}
