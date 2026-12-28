using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing;

/// <summary>Additional host status check. Only an explicit good result permits signing or delivery.</summary>
public interface IPdfCertificateStatusProvider
{
    ValueTask<PdfCertificateStatus> CheckAsync(X509Certificate2 certificate, CancellationToken cancellationToken);
}
