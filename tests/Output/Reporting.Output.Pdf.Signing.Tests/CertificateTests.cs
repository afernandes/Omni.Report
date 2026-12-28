using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class CertificateTests
{
    [Fact]
    public async Task FromPfx_EphemeralCredential_SignsWithExpectedIdentity()
    {
        using var identity = new TestIdentity();
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var pfx = identity.Certificate.Export(X509ContentType.Pfx, password);
        try
        {
            Assert.ThrowsAny<CryptographicException>(() => PdfSigningCredential.FromPfx(pfx, "wrong"));
            using var credential = PdfSigningCredential.FromPfx(pfx, password);
            Assert.Equal(identity.Certificate, credential.Identity);
            identity.Grant = credential.CreateGrant(identity.Grant!.ChainPolicy);
            var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
            using var output = new MemoryStream();
            await new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, output);
            Assert.True(output.Length > 0);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pfx);
        }
    }

    [Fact]
    public void SelectCredential_InMemoryStore_RequiresExactFingerprintAndPrivateKey()
    {
        using var identity = new TestIdentity();
        using var other = new TestIdentity();
        var hash = identity.Certificate.GetCertHash(HashAlgorithmName.SHA256);
        var publicOnly = X509CertificateLoader.LoadCertificate(identity.Certificate.RawData);
        Assert.Throws<CryptographicException>(() => PdfSigningCredential.SelectCredential(new(publicOnly), hash));
        using var selected = PdfSigningCredential.SelectCredential(new() { other.Certificate, identity.Certificate }, hash);
        Assert.Same(identity.Certificate, selected.Identity);
        Assert.Throws<ArgumentException>(() => PdfSigningCredential.FromStore(StoreLocation.CurrentUser, "01"));
    }

    [Fact]
    public void SelectCredential_AmbiguousIdentity_RejectsBeforeSigning()
    {
        using var identity = new TestIdentity();
        var hash = identity.Certificate.GetCertHash(HashAlgorithmName.SHA256);
        var duplicate = X509CertificateLoader.LoadCertificate(identity.Certificate.RawData);
        Assert.Throws<CryptographicException>(() =>
            PdfSigningCredential.SelectCredential(new() { identity.Certificate, duplicate }, hash));
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(1)]
    public void CheckCertificate_OutsideValidityPeriod_RejectsCertificate(int days)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test only", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var start = DateTimeOffset.UtcNow.AddDays(days);
        using var cert = request.CreateSelfSigned(start, start.AddDays(1));
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust };
        policy.CustomTrustStore.Add(cert);
        Assert.Throws<CryptographicException>(() => PdfSignatureVerifier.CheckCertificate(cert, policy));
    }

    [Theory]
    [InlineData(PdfCertificateStatus.Unknown)]
    [InlineData(PdfCertificateStatus.Revoked)]
    public async Task ExportAsync_BadStatus_PreventsSigning(PdfCertificateStatus status)
    {
        using var identity = new TestIdentity();
        var signer = new TestCmsSigner(() => throw new InvalidOperationException());
        identity.Grant = identity.Grant! with { StatusProvider = new TestCertificateStatus(status), Signer = signer };
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<CryptographicException>(() => new PdfSigningOptions().WithDigitalSignature(identity)
            .DrawAsync("Test", output, _ => throw new InvalidOperationException()));
        Assert.Equal(0, output.Length);
        Assert.Equal(0, signer.Calls);
    }

    [Fact]
    public async Task ExportAsync_RevokedBeforeDelivery_DiscardsSignedBytes()
    {
        using var identity = new TestIdentity();
        var status = new TestCertificateStatus(PdfCertificateStatus.Good, PdfCertificateStatus.Revoked);
        identity.Grant = identity.Grant! with { StatusProvider = status };
        using var output = new MemoryStream();
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        await Assert.ThrowsAsync<CryptographicException>(() => new PdfSigningOptions().WithDigitalSignature(identity)
            .ExportAsync(report, output));
        Assert.Equal(2, status.Checks);
        Assert.Equal(0, output.Length);
    }
}
