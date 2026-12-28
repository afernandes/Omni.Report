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
}
