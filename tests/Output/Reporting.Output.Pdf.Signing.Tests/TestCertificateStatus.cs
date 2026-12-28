using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing.Tests;

internal sealed class TestCertificateStatus(params PdfCertificateStatus[] results) : IPdfCertificateStatusProvider
{
    public int Checks { get; private set; }

    public ValueTask<PdfCertificateStatus> CheckAsync(X509Certificate2 certificate, CancellationToken cancellationToken)
        => ValueTask.FromResult(results[Checks++]);
}
