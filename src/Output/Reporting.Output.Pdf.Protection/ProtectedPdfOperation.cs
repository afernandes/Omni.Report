using Reporting.Layout;

namespace Reporting.Output.Pdf.Protection;

internal sealed class ProtectedPdfOperation(SkiaPdfExporter renderer, PdfProtectionProvider provider,
    PdfProtectionRequest request, PdfProtectionDecision decision,
    IProgress<PdfProtectionStage>? progress) : IProtectedPdfExporter
{
    private int _started;
    public string Format => renderer.Format;
    public string FileExtension => renderer.FileExtension;
    public string ContentType => renderer.ContentType;

    public void Export(RenderedReport report, Stream output) =>
        throw new NotSupportedException("Use asynchronous PDF protection.");

    public Task ExportAsync(RenderedReport report, Stream output, CancellationToken cancellationToken = default) =>
        ExportPagesAsync(report.Name, report.Pages, output, cancellationToken);

    public Task ExportPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken = default)
    {
        if (reportName != request.DocumentName || pages.Count != (request.Selection?.Count ?? request.PageCount) ||
            Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("The authorized PDF operation no longer matches this download.");
        }

        var authorized = new AuthorizedPdfPages(pages, request.Selection?.From ?? 1);
        return provider.WriteAsync(decision, request.Permissions,
            stream => renderer.ExportPagesAsync(reportName, authorized, stream, cancellationToken),
            output, progress, cancellationToken);
    }
}
