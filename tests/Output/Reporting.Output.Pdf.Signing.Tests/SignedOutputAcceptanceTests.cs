using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class SignedOutputAcceptanceTests
{
    [Fact]
    public async Task Verify_ChangedBytesUnexpectedRevisionOrWrongIdentity_RejectsFile()
    {
        using var identity = new TestIdentity();
        using var other = new TestIdentity();
        using var output = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        await new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output);
        var bytes = output.ToArray();
        SignedOutputCheck.Verify(bytes, identity.Certificate);
        Assert.Throws<CryptographicException>(() => SignedOutputCheck.Verify(bytes, other.Certificate));
        byte[] appended = [.. bytes, .. "%%EOF\n"u8];
        Assert.Throws<InvalidDataException>(() => SignedOutputCheck.Verify(appended, identity.Certificate));
        bytes[7] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => SignedOutputCheck.Verify(bytes, identity.Certificate));
    }

    [Fact]
    public async Task ExportAsync_MissingPrivateKey_LeavesDestinationEmpty()
    {
        using var identity = new TestIdentity();
        using var certificate = X509CertificateLoader.LoadCertificate(identity.Certificate.RawData);
        identity.Grant = identity.Grant! with { Signer = new LocalPdfCmsSigner(certificate) };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<CryptographicException>(() =>
            new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output));
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_ServiceUnavailable_DoesNotRetryOrDeliver()
    {
        using var identity = new TestIdentity();
        var service = new SimulatedCmsService(identity.Grant!.Signer) { Hang = true };
        identity.Grant = identity.Grant with { Signer = new RemotePdfCmsSigner(service, TimeSpan.FromMilliseconds(100)) };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        var error = await Assert.ThrowsAsync<PdfSigningOutcomeUnknownException>(() =>
            new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output));
        Assert.Equal(identity.LastRequest!.OperationId, error.OperationId);
        Assert.Equal(1, service.Submissions);
        Assert.Equal(1, service.Queries);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_RemoteSignatureForDifferentContent_RejectsBeforeDelivery()
    {
        using var identity = new TestIdentity();
        byte[] response = await identity.Grant!.Signer.SignAsync(Guid.NewGuid(), new byte[] { 1 }, default);
        var service = new SimulatedCmsService(new TestCmsSigner(() => response));
        identity.Grant = identity.Grant with { Signer = new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(5)) };
        using var output = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        await Assert.ThrowsAnyAsync<CryptographicException>(() =>
            new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output));
        Assert.Equal(1, service.Submissions);
        Assert.Equal(0, output.Length);
    }
}
