using Reporting.Layout;

namespace Reporting.Output;

/// <summary>Optional capability for exporters that read individual pages. The list is valid until the
/// returned task completes. Its indexes are relative to the selection and page numbers are original.</summary>
public interface IPageReportExporter : IReportExporter
{
    /// <summary>Writes the selected pages to a caller-owned destination.</summary>
    Task ExportPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken = default);
}
