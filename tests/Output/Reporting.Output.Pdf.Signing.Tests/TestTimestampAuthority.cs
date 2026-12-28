using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing.Tests;

internal sealed class TestTimestampAuthority : IPdfTimestampAuthority, IDisposable
{
    private readonly RSA _key = RSA.Create(2048);
    internal X509Certificate2 Certificate { get; }
    internal PdfTimestampPolicy Policy { get; }
    internal bool WrongNonce { get; init; }
    internal bool Corrupt { get; init; }

    public TestTimestampAuthority()
    {
        var request = new CertificateRequest("CN=Test timestamp authority", _key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new("1.3.6.1.5.5.7.3.8") }, critical: true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        var now = DateTimeOffset.UtcNow;
        Certificate = request.CreateSelfSigned(now.AddMinutes(-10), now.AddDays(1));
        var chain = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        chain.CustomTrustStore.Add(Certificate);
        Policy = new(this, Certificate) { ChainPolicy = chain };
    }

    public ValueTask<byte[]> RequestAsync(ReadOnlyMemory<byte> request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Rfc3161TimestampRequest.TryDecode(request, out var parsed, out int consumed) || consumed != request.Length)
            throw new InvalidDataException("Invalid timestamp request.");
        var info = new Rfc3161TimestampTokenInfo(new Oid("1.2.3.4.5"), parsed.HashAlgorithmId, parsed.GetMessageHash(),
            new byte[] { 1 }, DateTimeOffset.UtcNow, nonce: WrongNonce ? new byte[] { 2 } : parsed.GetNonce());
        var attributes = new AsnWriter(AsnEncodingRules.DER);
        using (attributes.PushSequence())
        using (attributes.PushSequence())
        using (attributes.PushSequence())
        {
            attributes.WriteOctetString(Certificate.GetCertHash(HashAlgorithmName.SHA256));
        }
        var signer = new CmsSigner(Certificate) { IncludeOption = X509IncludeOption.EndCertOnly };
        signer.SignedAttributes.Add(new AsnEncodedData(new Oid("1.2.840.113549.1.9.16.2.47"), attributes.Encode()));
        var cms = new SignedCms(new ContentInfo(new Oid("1.2.840.113549.1.9.16.1.4"), info.Encode()));
        cms.ComputeSignature(signer, silent: true);
        var response = new AsnWriter(AsnEncodingRules.DER);
        using (response.PushSequence())
        {
            using (response.PushSequence()) response.WriteInteger(0);
            response.WriteEncodedValue(cms.Encode());
        }
        var bytes = response.Encode();
        if (Corrupt) bytes[^1] ^= 1;
        return ValueTask.FromResult(bytes);
    }

    public void Dispose()
    {
        Certificate.Dispose();
        _key.Dispose();
    }
}
