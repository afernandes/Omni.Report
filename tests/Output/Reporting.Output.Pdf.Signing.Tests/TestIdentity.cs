using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing.Tests;

internal sealed class TestIdentity : IPdfSigningAuthorizer, IDisposable
{
    private readonly RSA _key = RSA.Create(2048);
    public X509Certificate2 Certificate { get; }
    public PdfSigningGrant? Grant { get; set; }
    public PdfSigningRequest? LastRequest { get; private set; }

    public TestIdentity()
    {
        var request = new CertificateRequest("CN=OmniReport Test Only", _key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        var now = DateTimeOffset.UtcNow;
        Certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(1));
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        policy.CustomTrustStore.Add(Certificate);
        Grant = new(Certificate, new LocalPdfCmsSigner(Certificate)) { ChainPolicy = policy };
    }

    public ValueTask<PdfSigningGrant?> AuthorizeAsync(PdfSigningRequest request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        return ValueTask.FromResult(Grant);
    }

    public void Dispose()
    {
        Certificate.Dispose();
        _key.Dispose();
    }
}
