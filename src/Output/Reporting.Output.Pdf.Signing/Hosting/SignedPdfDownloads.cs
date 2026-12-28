namespace Reporting.Output.Pdf.Signing;

internal sealed class SignedPdfDownloads(SignedPdfExporter exporter) : ISignedPdfDownloads
{
    public bool Supports(PdfProfile profile) => exporter.Supports(profile);

    public ISignedPdfExporter Create(PdfProfile profile, int pageCount, PageRange? selection = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageCount);
        if (selection is { } range && (range.From < 1 || range.To > pageCount))
            throw new ArgumentOutOfRangeException(nameof(selection));
        return new SignedPdfOperation(exporter.ForDownload(profile), pageCount, selection);
    }
}
