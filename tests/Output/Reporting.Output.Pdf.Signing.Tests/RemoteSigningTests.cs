using Reporting.Samples.CodeFirst.Reports;
using System.Security.Cryptography.X509Certificates;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class RemoteSigningTests
{
    [Fact]
    public async Task ExportAsync_ResponseLost_QueriesOriginalOperationOnce()
    {
        using var identity = new TestIdentity();
        var service = new SimulatedCmsService(identity.Grant!.Signer) { LoseResponse = true };
        using var publicIdentity = X509CertificateLoader.LoadCertificate(identity.Certificate.RawData);
        Assert.False(publicIdentity.HasPrivateKey);
        identity.Grant = identity.Grant with
        {
            Identity = publicIdentity,
            Signer = new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(10))
        };
        using var output = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        await new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output);
        Assert.True(output.Length > 0);
        Assert.Equal(1, service.Submissions);
        Assert.Equal(1, service.Signatures);
        Assert.Equal(1, service.Queries);
    }

    [Fact]
    public async Task SignAsync_OperationReused_OnlyAcceptsIdenticalContent()
    {
        using var identity = new TestIdentity();
        var service = new SimulatedCmsService(identity.Grant!.Signer);
        var signer = new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(10));
        var id = Guid.NewGuid();
        var first = await signer.SignAsync(id, new byte[] { 1 }, default);
        Assert.Equal(first, await signer.SignAsync(id, new byte[] { 1 }, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => signer.SignAsync(id, new byte[] { 2 }, default).AsTask());
        Assert.Equal(1, service.Signatures);
    }

    [Fact]
    public async Task SignAsync_TimeoutWithoutReceipt_ReportsOriginalOperation()
    {
        using var identity = new TestIdentity();
        var service = new SimulatedCmsService(identity.Grant!.Signer) { Hang = true };
        var signer = new RemotePdfCmsSigner(service, TimeSpan.FromMilliseconds(100));
        var id = Guid.NewGuid();
        var error = await Assert.ThrowsAsync<PdfSigningOutcomeUnknownException>(() =>
            signer.SignAsync(id, new byte[] { 1 }, default).AsTask());
        Assert.Equal(id, error.OperationId);
        Assert.Equal(1, service.Submissions);
        Assert.Equal(1, service.Queries);
    }

    [Fact]
    public async Task SignAsync_AccessDenied_NoQueryOrRetry()
    {
        using var identity = new TestIdentity();
        var service = new SimulatedCmsService(identity.Grant!.Signer) { Deny = true };
        var signer = new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(10));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => signer.SignAsync(Guid.NewGuid(), new byte[] { 1 }, default).AsTask());
        Assert.Equal(1, service.Submissions);
        Assert.Equal(0, service.Queries);
    }

    [Fact]
    public async Task SignAsync_ClientCancels_DoesNotStartAnotherOperation()
    {
        using var identity = new TestIdentity();
        var service = new SimulatedCmsService(identity.Grant!.Signer) { Hang = true };
        using var source = new CancellationTokenSource();
        var signer = new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(10));
        var pending = signer.SignAsync(Guid.NewGuid(), new byte[] { 1 }, source.Token).AsTask();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(1, service.Submissions);
        Assert.Equal(0, service.Queries);
    }
}
