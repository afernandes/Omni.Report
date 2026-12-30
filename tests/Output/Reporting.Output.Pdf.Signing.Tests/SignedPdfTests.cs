using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class SignedPdfTests
{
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
