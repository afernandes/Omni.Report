using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class PdfOperationTests
{
    [Fact]
    public void ForExport_PartialMetadataAndExplicitFlags_InheritsOnlyOmittedDefaults()
    {
        var defaults = new PdfOptionsBuilder()
            .Defaults(pdf => pdf.Metadata(title: "Host", author: "Accounting").Metadata(subject: "Sales"))
            .ImageQuality(90, 300).BrowserPrinting(false).Build();
        var effective = defaults.ForExport(pdf => pdf.Metadata(title: "Draft").Title("Final")
            .ImageQuality(70).SubsetFonts(false).Keywords("Invoice", "Sales"));
        Assert.Equal("Final", effective.Title);
        Assert.Equal("Accounting", effective.Author);
        Assert.Equal("Sales", effective.Subject);
        Assert.Equal("Invoice, Sales", effective.Keywords);
        Assert.Equal(300, effective.MaxImageDpi);
        Assert.Equal(70, effective.ImageQuality);
        Assert.False(effective.SubsetFonts);
        Assert.False(effective.AllowBrowserPrinting);
        Assert.Null(effective.ForExport(pdf => pdf.Author(null)).Author);
        Assert.Equal("Host", defaults.Title);
        Assert.True(defaults.SubsetFonts);
    }

    [Fact]
    public async Task ExportAsync_ConcurrentFiles_LeavesRegisteredDefaultsUnchanged()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var exporter = new SkiaPdfExporter(new PdfExportOptions { Title = "Host", Author = "Accounting" });
        async Task VerifyAsync(string? title)
        {
            using var output = new MemoryStream();
            if (title is null)
                await exporter.ExportAsync(report, output);
            else
                await exporter.ExportAsync(report, output, pdf => pdf.Title(title));

            using var document = PdfDocument.Open(output.ToArray());
            Assert.Equal(title ?? "Host", document.Information.Title);
            Assert.Equal("Accounting", document.Information.Author);
        }

        await Task.WhenAll(Task.Run(() => VerifyAsync("First")), Task.Run(() => VerifyAsync("Second")));
        await VerifyAsync(null);
    }

    [Fact]
    public async Task ExportAsync_PreparedAndCanvasFiles_UseSameMetadata()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        using var prepared = new MemoryStream();
        using var canvas = new MemoryStream();
        static void Configure(PdfOperationBuilder pdf) => pdf.Title("Per file").Author("Sales");
        await new SkiaPdfExporter().ExportAsync(package, prepared, Configure, selection: PageRange.Parse("1"));
        using (var context = PdfExportOptions.Default.CreateCanvasContext(canvas, "Fallback", Configure, leaveOpen: true))
        {
            RenderedReportPlayer.PlayPage(report.Pages[0], context);
        }

        foreach (var output in new[] { prepared, canvas })
        {
            using var document = PdfDocument.Open(output.ToArray());
            Assert.Equal(1, document.NumberOfPages);
            Assert.Equal("Per file", document.Information.Title);
            Assert.Equal("Sales", document.Information.Author);
        }
    }

    [Fact]
    public async Task ExportAsync_DisallowedProfile_RejectsBeforeWriting()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SkiaPdfExporter().ExportAsync(report, output, pdf => pdf.Profile(PdfProfile.PdfA2b)));
        Assert.Empty(output.ToArray());
    }
}
