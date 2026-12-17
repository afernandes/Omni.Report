using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Samples.BlazorServer.Components.Pages;

internal static class RichTextPreview
{
    public static Task<PreparedReport> OpenAsync(ReportDrillthrough target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (target.ReportName != Sample34_RichTablix.ReceiptTarget ||
            !target.Parameters.TryGetValue("Id", out var value) || !int.TryParse(value?.ToString(), out int id))
        {
            throw new InvalidOperationException("Expected a receipt number.");
        }

        return PrepareAsync(Sample32_RichReceipt.BuildFor(id), token);
    }

    public static async Task<PreparedReport> PrepareAsync(Report report, CancellationToken token)
    {
        using var measurer = new SkiaRenderingContext();
        return await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            Measurer = measurer,
            DataSources = report.DataSources
        }, cancellationToken: token);
    }
}
