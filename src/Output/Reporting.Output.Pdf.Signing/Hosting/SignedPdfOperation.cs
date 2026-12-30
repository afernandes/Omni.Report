using Reporting.Layout;

namespace Reporting.Output.Pdf.Signing;

internal sealed class SignedPdfOperation(SignedPdfExporter exporter, int pageCount, PageRange? selection)
    : ISignedPdfExporter, IConfigurablePdfExporter
{
    public string Format => "pdf";
    public string FileExtension => ".pdf";
    public string ContentType => "application/pdf";
    public PdfProfile Profile => exporter.Profile;
    public bool AllowProfileSelection => exporter.Supports(PdfProfile.Standard) && exporter.Supports(PdfProfile.PdfA2b);

    public IProfiledPdfExporter WithProfile(PdfProfile profile) =>
        new SignedPdfOperation(exporter.ForDownload(profile), pageCount, selection);

    public IConfigurablePdfExporter WithOptions(PdfOperationBuilder operation) =>
        new SignedPdfOperation(exporter.WithOptions(operation), pageCount, selection);

    public void Export(RenderedReport report, Stream output) =>
        throw new NotSupportedException("Use asynchronous PDF signing.");

    public Task ExportAsync(RenderedReport report, Stream output, CancellationToken cancellationToken = default) =>
        ExportPagesAsync(report.Name, report.Pages, output, cancellationToken);

    public Task ExportPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken = default)
    {
        if (pages.Count != (selection?.Count ?? pageCount))
            throw new InvalidOperationException("The selected page count changed.");
        return exporter.ExportSelectionAsync(reportName, pages, pageCount, selection, output, cancellationToken);
    }

    public string FailureMessage(Exception error) => error switch
    {
        UnauthorizedAccessException => "Signing was not authorized for this document or page range.",
        PdfSigningOutcomeUnknownException => "Signature status unknown. Contact the administrator before trying again.",
        _ => "The signed PDF could not be delivered. Check the operation with the administrator."
    };
}
