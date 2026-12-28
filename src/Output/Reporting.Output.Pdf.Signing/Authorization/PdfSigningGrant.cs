using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing;

/// <summary>All credentials are borrowed from the host for one operation only.</summary>
public sealed record PdfSigningGrant(X509Certificate2 Identity, IPdfCmsSigner Signer)
{
    public IPdfCertificateStatusProvider? StatusProvider { get; init; }
    public PdfTimestampPolicy? Timestamp { get; init; }
    public bool AllowPartialDocument { get; init; }
    public X509ChainPolicy? ChainPolicy { get; init; }
}
