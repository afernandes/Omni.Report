using PdfSharp.Pdf.IO;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Protection.Tests;

public sealed class ProtectedDocumentTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportAsync_PageFormChoice_ComposesBeforeDelivery(bool include)
    {
        var image = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");
        var setup = new Reporting.Paper.PhysicalPageSetup(Reporting.Paper.PaperSize.A4)
        {
            Form = new Reporting.Paper.PageForm(image) { Destinations = Reporting.Paper.PageFormDestination.Digital }
        };
        var report = new RenderedReport("Order", new([new RenderedPage(1, setup, default)]));
        using var output = new MemoryStream();
        using var provider = new PdfProtectionProvider();
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        await exporter.ExportAsync(report, output, pdf => pdf.IncludePageForm(include));
        output.Position = 0;
        using var document = PdfReader.Open(output, TestProtectionPolicy.Reader, PdfDocumentOpenMode.Import);
        var resources = document.Pages[0].Elements.GetDictionary("/Resources");
        Assert.Equal(include, resources?.Elements.GetDictionary("/XObject")?.Elements.Count > 0);
    }

    [Theory]
    [InlineData("contract")]
    [InlineData("matrix")]
    [InlineData("shipping")]
    public async Task ExportAsync_ComplexDocument_ReopensSelectedPagesWithoutMaterializing(string name)
    {
        var definition = name switch
        {
            "matrix" => Sample24_PaginatedSalesMatrix.Build(true),
            "shipping" => new Sample40_Shipping().Build(),
            _ => Sample33_RichContract.Build()
        };
        var report = await definition.PaginateAsync();
        var selection = new PageRange(Math.Max(1, report.PageCount - 1), report.PageCount);
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        using var provider = new PdfProtectionProvider();
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        using var output = new MemoryStream();
        await exporter.ExportAsync(package, output, selection: selection);
        output.Position = 0;
        using var document = PdfReader.Open(output, TestProtectionPolicy.Reader, PdfDocumentOpenMode.Import);
        Assert.Equal(selection.Count, document.PageCount);
        if (Environment.GetEnvironmentVariable("OMNI_PROTECTION_CORPUS") is not { } folder) return;
        Directory.CreateDirectory(folder);
        using var baseline = new MemoryStream();
        await new SkiaPdfExporter().ExportAsync(report, baseline, selection);
        await File.WriteAllBytesAsync(Path.Combine(folder, name + ".original.pdf"), baseline.ToArray());
        await File.WriteAllBytesAsync(Path.Combine(folder, name + ".protected.pdf"), output.ToArray());
        await File.WriteAllBytesAsync(Path.Combine(folder, name + ".repdoc"), file.ToArray());
    }
}
