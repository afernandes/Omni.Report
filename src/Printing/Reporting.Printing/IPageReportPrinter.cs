using Reporting.Layout;

namespace Reporting.Printing;

/// <summary>A printer that can load selected pages by index. The list remains valid until the job returns.</summary>
public interface IPageReportPrinter : IReportPrinter
{
    /// <summary>Prints the pages with the supplied range, copy and collation settings.</summary>
    Task<PrintResult> PrintPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages,
        PrintOptions options, CancellationToken cancellationToken = default);
}
