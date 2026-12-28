using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing;

/// <summary>Opt-in RFC 3161 signature timestamp. The expected TSA certificate is pinned by the host.</summary>
public sealed class PdfTimestampPolicy(IPdfTimestampAuthority authority, X509Certificate2 expectedCertificate)
{
    private const string TimestampToken = "1.2.840.113549.1.9.16.2.14";
    private const string TimestampUsage = "1.3.6.1.5.5.7.3.8";

    public X509ChainPolicy? ChainPolicy { get; init; }
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(expectedCertificate);
        if (Timeout <= TimeSpan.Zero || Timeout > TimeSpan.FromMinutes(5)) throw new ArgumentOutOfRangeException(nameof(Timeout));
        var usage = expectedCertificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().SingleOrDefault();
        if (usage is not { Critical: true } || usage.EnhancedKeyUsages.Count != 1 ||
            usage.EnhancedKeyUsages[0].Value != TimestampUsage)
        {
            throw new CryptographicException("The timestamp certificate must be dedicated to timestamping.");
        }
        PdfSignatureVerifier.CheckCertificate(expectedCertificate, ChainPolicy);
    }

    internal async Task<byte[]> AttachAsync(SignedCms cms, int capacity, CancellationToken token)
    {
        var signer = cms.SignerInfos[0];
        if (signer.UnsignedAttributes.Cast<CryptographicAttributeObject>().Any(a => a.Oid.Value == TimestampToken))
            throw new CryptographicException("An existing timestamp cannot be replaced.");
        var nonce = RandomNumberGenerator.GetBytes(16);
        var request = Rfc3161TimestampRequest.CreateFromSignerInfo(signer, HashAlgorithmName.SHA256,
            nonce: nonce, requestSignerCertificates: true);
        var started = DateTimeOffset.UtcNow;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(Timeout);
        var response = await authority.RequestAsync(request.Encode(), timeout.Token).AsTask()
            .WaitAsync(timeout.Token).ConfigureAwait(false);
        timeout.Token.ThrowIfCancellationRequested();
        if (response is null || response.Length > capacity + 1024)
            throw new CryptographicException("Invalid timestamp response size.");
        var stamp = request.ProcessResponse(response, out int consumed);
        var time = stamp.TokenInfo.Timestamp;
        if (consumed != response.Length || time < started.AddMinutes(-5) || time > DateTimeOffset.UtcNow.AddMinutes(5)
            || time < expectedCertificate.NotBefore.ToUniversalTime() || time > expectedCertificate.NotAfter.ToUniversalTime()
            || !stamp.VerifySignatureForSignerInfo(signer, out var actual) || actual is null
            || !actual.RawDataMemory.Span.SequenceEqual(expectedCertificate.RawDataMemory.Span))
        {
            throw new CryptographicException("The timestamp could not be verified.");
        }
        PdfSignatureVerifier.CheckCertificate(expectedCertificate, ChainPolicy);
        signer.AddUnsignedAttribute(new AsnEncodedData(new Oid(TimestampToken), stamp.AsSignedCms().Encode()));
        return cms.Encode();
    }
}
