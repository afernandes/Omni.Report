using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing;

internal static class PdfSignatureVerifier
{
    internal static async ValueTask CheckIdentityAsync(PdfSigningGrant grant, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(grant.Identity);
        ArgumentNullException.ThrowIfNull(grant.Signer);
        token.ThrowIfCancellationRequested();
        CheckCertificate(grant.Identity, grant.ChainPolicy);
        if (grant.StatusProvider is { } provider)
        {
            var status = await provider.CheckAsync(grant.Identity, token).ConfigureAwait(false);
            if (status != PdfCertificateStatus.Good)
                throw new CryptographicException("Certificate status is revoked or unknown.");
        }
        token.ThrowIfCancellationRequested();
    }

    internal static void CheckCertificate(X509Certificate2 certificate, X509ChainPolicy? policy)
    {
        using var chain = new X509Chain();
        if (policy is not null) chain.ChainPolicy = policy.Clone();
        chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
        var now = DateTimeOffset.UtcNow.UtcDateTime;
        if (now < certificate.NotBefore.ToUniversalTime() || now > certificate.NotAfter.ToUniversalTime())
            throw new CryptographicException("The certificate is outside its validity period.");
        chain.ChainPolicy.VerificationTime = now;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        var usage = certificate.Extensions.OfType<X509KeyUsageExtension>().FirstOrDefault();
        if (usage is not null && (usage.KeyUsages & (X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation)) == 0)
            throw new CryptographicException("Certificate does not allow signing.");
        if (!chain.Build(certificate))
            throw new CryptographicException("Signing identity is not trusted.");
    }

    internal static SignedCms Verify(byte[] content, byte[] signature, X509Certificate2 expected)
    {
        // SignedCms can also decode attached messages. Require an absent encapsulated payload.
        var reader = new AsnReader(signature, AsnEncodingRules.BER);
        var envelope = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        const string signedData = "1.2.840.113549.1.7.2";
        if (envelope.ReadObjectIdentifier() != signedData) throw Invalid();
        var message = envelope.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, true)).ReadSequence();
        message.ReadInteger();
        message.ReadSetOf();
        var payload = message.ReadSequence();
        if (payload.ReadObjectIdentifier() != "1.2.840.113549.1.7.1" || payload.HasData) throw Invalid();

        var cms = new SignedCms(new ContentInfo(content), detached: true);
        cms.Decode(signature);
        if (cms.SignerInfos.Count != 1) throw Invalid();
        var signer = cms.SignerInfos[0];
        if (signer.Certificate is not { } actual || !actual.RawDataMemory.Span.SequenceEqual(expected.RawDataMemory.Span)
            || signer.DigestAlgorithm.Value is not ("2.16.840.1.101.3.4.2.1" or "2.16.840.1.101.3.4.2.2" or "2.16.840.1.101.3.4.2.3"))
        {
            throw Invalid();
        }
        cms.CheckSignature(verifySignatureOnly: true);
        return cms;
    }

    private static CryptographicException Invalid() => new("Unexpected CMS content or signing identity.");
}
