using Reporting.Layout;
using Reporting.Output;

namespace Reporting.Designer.Blazor.Tests;

internal sealed class DeferredPageExporter : IPageReportExporter
{
    public string Format => "probe";
    public string ContentType => "application/octet-stream";
    public string FileExtension => ".probe";
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Export(RenderedReport report, Stream output) => throw new InvalidOperationException("Expected page access.");

    public async Task ExportPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken = default)
    {
        Started.SetResult();
        await Release.Task.WaitAsync(cancellationToken);
        await output.WriteAsync(new byte[] { checked((byte)pages[0].PageNumber) }, cancellationToken);
    }
}
