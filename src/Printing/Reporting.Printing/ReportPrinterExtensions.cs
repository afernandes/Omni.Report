using Reporting.Layout;

namespace Reporting.Printing;

/// <summary>Dispatches a prepared print job according to the driver's page access capability.</summary>
public static class ReportPrinterExtensions
{
    /// <summary>Prints the whole document or a selection of zero-based indexes. Driver options apply
    /// to that selection. Existing drivers receive a materialized document with its diagnostics.</summary>
    public static async Task<PrintResult> PrintPreparedAsync(this IReportPrinter printer, IPreparedPageSource report,
        PrintOptions options, IEnumerable<int>? indexes = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(options);
        using var pages = report.OpenPages(indexes, cancellationToken);
        if (printer is IPageReportPrinter incremental)
        {
            return await incremental.PrintPagesAsync(report.Name, pages, options, cancellationToken).ConfigureAwait(false);
        }

        var selected = new RenderedReport(report.Name, new(pages)) { Diagnostics = report.Diagnostics, Globalization = report.Globalization };
        return await printer.PrintAsync(selected, options, cancellationToken).ConfigureAwait(false);
    }
}
