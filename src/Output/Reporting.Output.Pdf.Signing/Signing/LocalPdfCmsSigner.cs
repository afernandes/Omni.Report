using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing;

/// <summary>Uses a host-owned signing certificate. No interactive key selection.</summary>
public sealed class LocalPdfCmsSigner(X509Certificate2 certificate) : IPdfCmsSigner
{
    public ValueTask<byte[]> SignAsync(Guid operationId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(SignContent(content.ToArray(), cancellationToken));
    }

    internal byte[] SignContent(byte[] content, CancellationToken cancellationToken)
    {
        if (!certificate.HasPrivateKey)
            throw new CryptographicException("The signing key is unavailable.");
        var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, certificate)
        {
            IncludeOption = X509IncludeOption.EndCertOnly,
            DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1")
        };
        var cms = new SignedCms(new ContentInfo(content), detached: true);
        cms.ComputeSignature(signer, silent: true);
        cancellationToken.ThrowIfCancellationRequested();
        return cms.Encode();
    }
}
