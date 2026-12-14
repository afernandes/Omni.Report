using Reporting.Designer.Blazor.Services;
using Reporting.Layout;

namespace Reporting.Designer.Blazor.Tests;

internal sealed class RecordingDesignerPrinter : IDesignerPrintService
{
    public bool SupportsDirectPrint => false;
    public List<(string Name, PrintRequest Request)> Jobs { get; } = [];
    public Exception? Failure { get; set; }
    public TaskCompletionSource? Gate { get; set; }

    public Task<IReadOnlyList<DesignerPrinter>> ListPrintersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DesignerPrinter>>([]);

    public async Task PrintAsync(RenderedReport report, PrintRequest request, CancellationToken cancellationToken = default)
    {
        Jobs.Add((report.Name, request));
        if (Gate is not null) await Gate.Task.WaitAsync(cancellationToken);
        if (Failure is not null) throw Failure;
    }
}
