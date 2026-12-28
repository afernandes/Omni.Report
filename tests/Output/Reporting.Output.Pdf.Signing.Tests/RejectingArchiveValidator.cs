namespace Reporting.Output.Pdf.Signing.Tests;

internal sealed class RejectingArchiveValidator : IPdfArchiveValidator
{
    public bool ReceivedSignedBytes { get; private set; }

    public bool Validate(Stream document, PdfProfile profile, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(document, leaveOpen: true);
        ReceivedSignedBytes = !document.CanWrite && reader.ReadToEnd().Contains("/ByteRange", StringComparison.Ordinal);
        return false;
    }
}
