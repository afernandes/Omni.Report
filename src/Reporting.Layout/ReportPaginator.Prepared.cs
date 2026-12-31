namespace Reporting.Layout;

public sealed partial class ReportPaginator
{
    /// <summary>Prepares pages directly into bounded temporary storage without retaining a final
    /// <see cref="RenderedReport"/>. Sequential listings consume provider rows on demand. Sorting, aggregates
    /// and subreports use a data snapshot. Completion means the whole document is ready.
    /// Layout runs on a worker so an interactive host can process cancellation while it runs.</summary>
    public async Task<PreparedReport> PrepareAsync(PaginationRequest request,
        PreparedReportOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var document = new PreparedReport(request.Definition.Name, options ?? new());
        try
        {
            var run = CreateSession(request, document.Append);
            var result = await Task.Run(() => run.ExecuteAsync(request, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            document.Diagnostics = result.Diagnostics;
            document.Globalization = result.Globalization;
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }
}
