using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class SigningPolicyTests
{
    [Fact]
    public void AddPdfSigning_ScopedHost_DoesNotReplaceOrdinaryOutput()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IReportExporter>(new SkiaPdfExporter());
        services.AddPdfSigning<TestIdentity>(_ => new PdfSigningOptions());
        Assert.IsType<SkiaPdfExporter>(Assert.Single(services, d => d.ServiceType == typeof(IReportExporter)).ImplementationInstance);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(SignedPdfExporter)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(TestIdentity)).Lifetime);
    }

    [Fact]
    public async Task DrawAsync_AuthorizationDenied_DoesNotRender()
    {
        using var identity = new TestIdentity { Grant = null };
        using var target = new MemoryStream();
        var signer = new PdfSigningOptions().WithDigitalSignature(identity);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            signer.DrawAsync("Invoice", target, _ => throw new InvalidOperationException()));
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_PageSubset_RequiresExplicitAuthorization()
    {
        using var identity = new TestIdentity();
        var report = await new Sample40_Shipping().Build().PaginateAsync();
        using var data = new MemoryStream();
        RenderedReportFile.Save(report, data);
        data.Position = 0;
        using var package = RenderedReportFile.OpenPackage(data);
        using var target = new MemoryStream();
        var signer = new PdfSigningOptions().WithDigitalSignature(identity);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            signer.ExportAsync(package, target, new PageRange(1, 1)));
        Assert.Equal(new PageRange(1, 1), identity.LastRequest!.Selection);
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_WrongSigner_RejectsBeforeDelivery()
    {
        using var identity = new TestIdentity();
        using var other = new TestIdentity();
        identity.Grant = identity.Grant! with { Signer = new LocalPdfCmsSigner(other.Certificate) };
        using var target = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var exporter = new PdfSigningOptions().WithDigitalSignature(identity);
        await Assert.ThrowsAsync<CryptographicException>(() => exporter.ExportAsync(report, target));
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_UntrustedIdentity_FailsBeforeDrawing()
    {
        using var identity = new TestIdentity();
        identity.Grant = identity.Grant! with { ChainPolicy = null };
        using var target = new MemoryStream();
        var exporter = new PdfSigningOptions().WithDigitalSignature(identity);
        await Assert.ThrowsAsync<CryptographicException>(() =>
            exporter.DrawAsync("Invoice", target, _ => throw new InvalidOperationException()));
        Assert.Equal(0, target.Length);
    }

    [Theory]
    [InlineData(35000, 0)]
    [InlineData(1000000, 1)]
    public async Task ExportAsync_SizeExceeded_NeverRetriesOrDelivers(int limit, int calls)
    {
        using var identity = new TestIdentity();
        var signer = new TestCmsSigner(() => new byte[16385]);
        identity.Grant = identity.Grant! with { Signer = signer };
        using var target = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var exporter = new PdfSigningOptions { MaxDocumentBytes = limit }.WithDigitalSignature(identity);
        await Assert.ThrowsAsync<InvalidDataException>(() => exporter.ExportAsync(report, target));
        Assert.Equal(calls, signer.Calls);
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_CanceledByProvider_DoesNotRetry()
    {
        using var identity = new TestIdentity();
        using var source = new CancellationTokenSource();
        var signer = new TestCmsSigner(() =>
        {
            source.Cancel();
            return [];
        });
        identity.Grant = identity.Grant! with { Signer = signer };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output, source.Token));
        Assert.Equal(1, signer.Calls);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_ArchiveRejected_VerifiesSignedBytesBeforeDelivery()
    {
        using var identity = new TestIdentity();
        var options = new PdfSigningOptions { Pdf = new PdfExportOptions { Profile = PdfProfile.PdfA2b } };
        Assert.Throws<InvalidOperationException>(() => options.WithDigitalSignature(identity));
        var validator = new RejectingArchiveValidator();
        options = options with { Pdf = options.Pdf with { ArchiveValidator = validator } };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => options.WithDigitalSignature(identity).ExportAsync(report, output));
        Assert.True(validator.ReceivedSignedBytes);
        Assert.Equal(0, output.Length);
    }
}
