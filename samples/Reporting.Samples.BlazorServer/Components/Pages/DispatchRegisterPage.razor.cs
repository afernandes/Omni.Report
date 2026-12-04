using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class DispatchRegisterPage : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private PreparedReport? _document;

    protected override async Task OnInitializedAsync()
    {
        var report = Sample22_DispatchRegister.Build();
        var token = _lifetime.Token;
        try
        {
            var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
            {
                Definition = report.Definition,
                DataSources = report.DataSources,
            }, cancellationToken: token);
            if (token.IsCancellationRequested) prepared.Dispose();
            else _document = prepared;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
        _document?.Dispose();
    }
}
