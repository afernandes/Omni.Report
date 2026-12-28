using System.IO.Compression;
using System.Text;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class PdfProfileTests
{
    [Theory]
    [InlineData(PdfProfile.Standard)]
    [InlineData(PdfProfile.PdfA2b)]
    public async Task Export_NonSeekableDestination_PreservesNavigationAndPageCount(PdfProfile profile)
    {
        var contract = await Sample33_RichContract.Build().PaginateAsync();
        using var compressed = new MemoryStream();
        using (var output = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            Assert.False(output.CanSeek);
            new SkiaPdfExporter(new PdfExportOptions { Profile = profile }).Export(contract, output);
        }
        compressed.Position = 0;
        using var reader = new GZipStream(compressed, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        await reader.CopyToAsync(bytes);
        var content = Encoding.ASCII.GetString(bytes.ToArray());
        Assert.Contains("/Subtype /Link", content);
        Assert.Contains("/Dests", content);
        using var pdf = PdfDocument.Open(bytes.ToArray());
        Assert.Equal(contract.Pages.Count, pdf.NumberOfPages);
    }

    [Fact]
    public async Task CreateCanvasContext_NonSeekableDestination_WritesReadableArchive()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var options = new PdfExportOptions { Profile = PdfProfile.PdfA2b };
        using var compressed = new MemoryStream();
        using (var output = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        using (var context = options.CreateCanvasContext(output, "Sales", leaveOpen: true))
        {
            RenderedReportPlayer.PlayPage(report.Pages[0], context);
        }
        compressed.Position = 0;
        using var reader = new GZipStream(compressed, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        await reader.CopyToAsync(bytes);
        using var pdf = PdfDocument.Open(bytes.ToArray());
        Assert.Equal("Sales", pdf.Information.Title);
        Assert.Contains("pdfaid:part", Encoding.ASCII.GetString(bytes.ToArray()));
    }

    [Fact]
    public void WithProfile_DisabledOrInvalid_RejectsRequest()
    {
        Assert.Throws<InvalidOperationException>(() => new SkiaPdfExporter().WithProfile(PdfProfile.PdfA2b));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfOptionsBuilder().Profile((PdfProfile)100).Build());
        Assert.Throws<InvalidOperationException>(() => new PdfOptionsBuilder().BrowserPrinting(false).Build().ForPurpose(PdfPurpose.Print));
    }

    [Fact]
    public async Task Export_Archive_PreservesTextAndMetadataWithoutChangingDefault()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var options = new PdfOptionsBuilder().Profile(PdfProfile.Standard, allowSelection: true)
            .Metadata("Sales", "Test author").Build();
        var original = new SkiaPdfExporter(options);
        var archive = original.WithProfile(PdfProfile.PdfA2b).ExportToBytes(report);
        var standard = original.ExportToBytes(report);
        Assert.DoesNotContain("pdfaid:part", Encoding.ASCII.GetString(standard));
        var content = Encoding.ASCII.GetString(archive);
        Assert.Contains("<pdfaid:part>2</pdfaid:part>", content);
        Assert.Contains("<pdfaid:conformance>B</pdfaid:conformance>", content);
        Assert.Contains("/DestOutputProfile", content);
        Assert.Contains("/FontFile", content);
        Assert.Contains("/ID", content);
        using var pdf = PdfDocument.Open(archive);
        using var reference = PdfDocument.Open(standard);
        Assert.Equal("Sales", pdf.Information.Title);
        Assert.Equal("Test author", pdf.Information.Author);
        Assert.NotEmpty(pdf.GetPage(1).Text);
        Assert.Equal(reference.GetPages().Select(p => p.Text), pdf.GetPages().Select(p => p.Text));
    }

    [Theory]
    [InlineData(false, 10000000, true)]
    [InlineData(true, 10, false)]
    [InlineData(true, 10000000, true)]
    public async Task Export_VerificationPolicy_DeliversOnlyAcceptedArchives(bool accepted, long limit, bool called)
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var verifier = new TestArchiveValidator(accepted);
        var options = new PdfOptionsBuilder().Profile(PdfProfile.PdfA2b).VerifyArchives(verifier, limit).Build();
        var exporter = new SkiaPdfExporter(options);
        using var output = new MemoryStream();
        Assert.Throws<InvalidOperationException>(() => options.CreateCanvasContext(output, "Sales"));
        Assert.Equal(PdfProfile.Standard, options.ForPurpose(PdfPurpose.Print).Profile);
        if (accepted && called)
        {
            exporter.Export(report, output);
            Assert.Equal(verifier.Length, output.Length);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => exporter.Export(report, output));
            Assert.Equal(0, output.Length);
        }
        Assert.Equal(called, verifier.Length > 0);
        Assert.False(verifier.Document?.CanRead ?? false);
    }

    [Fact]
    public async Task Export_CanceledDuringVerification_DiscardsStagedDocument()
    {
        using var source = new CancellationTokenSource();
        var validator = new TestArchiveValidator(true, source);
        var options = new PdfOptionsBuilder().Profile(PdfProfile.PdfA2b).VerifyArchives(validator).Build();
        using var output = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new SkiaPdfExporter(options).ExportAsync(report, output, source.Token));
        Assert.Equal(0, output.Length);
        Assert.False(validator.Document!.CanRead);
    }
}
