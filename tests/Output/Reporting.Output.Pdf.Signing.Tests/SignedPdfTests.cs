using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class SignedPdfTests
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
        using var identity = new TestIdentity();
        var options = new PdfOptionsBuilder();
        if (Environment.GetEnvironmentVariable("OMNI_SIGNING_JAR") is { } jar)
        {
            options.Profile(PdfProfile.PdfA2b).VerifyArchives(new VeraPdfValidator(jar, Path.GetTempPath()));
        }
        var exporter = new PdfSigningOptions { Pdf = options.Build() }.WithDigitalSignature(identity);
        await exporter.ExportAsync(report, output, pdf => pdf.IncludePageForm(include));
        var bytes = output.ToArray();
        SignedOutputCheck.Verify(bytes, identity.Certificate);
        Assert.Equal(include, System.Text.Encoding.Latin1.GetString(bytes).Contains("/Subtype /Image", StringComparison.Ordinal));
        if (Environment.GetEnvironmentVariable("OMNI_SIGNED_CORPUS") is { } directory)
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(Path.Combine(directory, $"form-{include}.pdf"), bytes);
        }
    }

    [Fact]
    public async Task ExportAsync_StandardDocument_AppendsOneSignedRevision()
    {
        using var identity = new TestIdentity();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        await new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output);
        var bytes = output.ToArray();
        SignedOutputCheck.Verify(bytes, identity.Certificate);
        Assert.Equal(2, System.Text.Encoding.ASCII.GetString(bytes).Split("%%EOF").Length - 1);
        Assert.Throws<InvalidDataException>(() => SkiaPdfLayout.Read(bytes, PdfProfile.Standard));
        Assert.Equal(report.PageCount, identity.LastRequest?.PageCount);
        if (Environment.GetEnvironmentVariable("OMNI_SIGNED_CORPUS") is { } path)
            await File.WriteAllBytesAsync(Path.Combine(path, "standard.pdf"), bytes);
    }

    [Fact]
    public async Task DrawAsync_ProtectionRequested_RejectsBeforeSigningOrRendering()
    {
        using var identity = new TestIdentity();
        using var output = new MemoryStream();
        var exporter = new PdfSigningOptions().WithDigitalSignature(identity);
        var drawn = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => exporter.DrawAsync("Order", output,
            _ => drawn = true, pdf => pdf.Protection(p => p.AllowModify(false))));
        Assert.False(drawn);
        Assert.Null(identity.LastRequest);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_FileMetadata_IncludesChangesInSignedBytes()
    {
        using var identity = new TestIdentity();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        var exporter = new PdfSigningOptions().WithDigitalSignature(identity);
        await exporter.ExportAsync(report, output, pdf => pdf.Title("SignedOrder"));
        var bytes = output.ToArray();
        SignedOutputCheck.Verify(bytes, identity.Certificate);
        Assert.Contains("SignedOrder", System.Text.Encoding.ASCII.GetString(bytes));
    }
}
