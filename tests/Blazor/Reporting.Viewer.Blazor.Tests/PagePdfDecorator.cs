using Reporting.Layout;
using Reporting.Output;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class PagePdfDecorator(IPageReportExporter inner) : IPageReportExporter
{
    public string Format => inner.Format;
    public string FileExtension => inner.FileExtension;
    public string ContentType => inner.ContentType;

    public void Export(RenderedReport report, Stream output) =>
        throw new InvalidOperationException("Expected page-based PDF export.");

    public Task ExportPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken = default) =>
        inner.ExportPagesAsync(reportName, pages, output, cancellationToken);
}
