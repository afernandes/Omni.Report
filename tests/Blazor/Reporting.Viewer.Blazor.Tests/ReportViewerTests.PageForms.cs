using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Layout;
using Reporting.Paper;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task Export_IndexedForms_ResetsOmissionAndKeepsDocumentUnchanged()
    {
        using var stream = new MemoryStream();
        RenderedReportFile.Save(FormReport(), stream);
        if (Environment.GetEnvironmentVariable("OMNI_FORM_CORPUS") is { } directory)
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(Path.Combine(directory, "order.repdoc"), stream.ToArray());
        }
        stream.Position = 0;
        using var source = RenderedReportFile.OpenPackage(stream, new() { MaxMaterializedBytes = 1 });
        Assert.False(source.HasPageForm(0));
        Assert.True(source.HasPageForm(1));
        var images = new List<bool>();
        var cut = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, source)
            .Add(v => v.OnExportStream, delivery =>
            {
                using var pdf = PdfDocument.Open(delivery.Content);
                images.Add(pdf.GetPage(2).GetImages().Any());
                delivery.HandledByHost = true;
            }));
        for (int attempt = 0; attempt < 2; attempt++)
        {
            await cut.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
            Assert.Empty(cut.FindAll(".paper-dialog [value=PlainPaper]"));
            if (attempt == 0) cut.Find(".paper-dialog [value=PreprintedPaper]").Change(true);
            await cut.Find(".paper-dialog .primary").ClickAsync(new MouseEventArgs());
        }
        Assert.Equal(new[] { false, true }, images);
        Assert.True(source.HasPageForm(1));
    }

    [Fact]
    public async Task Print_SelectedPages_OnlyOffersOverridesForArtwork()
    {
        var printer = new RecordingReportPrinter();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, FormReport())
            .Add(v => v.Printer, printer)
            .Add(v => v.PrintOptions, new Reporting.Printing.PrintOptions("test") { PageRange = (1, 1) }));
        await cut.Find(PrintButton).ClickAsync(new MouseEventArgs());
        Assert.Empty(cut.FindAll(".paper-dialog"));
        Assert.Equal(PaperMode.UseDocumentSettings, printer.LastPaper);
        cut.Render(p => p.Add(v => v.PrintOptions,
            new Reporting.Printing.PrintOptions("test") { PageRange = (2, 2) }));
        await cut.Find(PrintButton).ClickAsync(new MouseEventArgs());
        cut.Find(".paper-dialog [value=PlainPaper]").Change(true);
        await cut.Find(".paper-dialog .primary").ClickAsync(new MouseEventArgs());
        Assert.Equal(PaperMode.PlainPaper, printer.LastPaper);
    }

    private static RenderedReport FormReport()
    {
        var image = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");
        var setup = new PhysicalPageSetup(PaperSize.A4);
        var form = new PageForm(image) { Destinations = PageFormDestination.Digital };
        return new RenderedReport("Order", new([
            new RenderedPage(1, setup, default),
            new RenderedPage(2, setup with { Form = form }, default)
        ]));
    }
}
