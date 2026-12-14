using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Documents;

/// <summary>Serializes navigation intent on the Designer dispatcher. A newer intent supersedes a pending one.</summary>
internal sealed class DocumentNavigation(DesignerState state, Func<Task<bool>> flush, Func<Task> suspend) : IDisposable
{
    private CancellationTokenSource? _pending;
    private bool _disposed;

    public void Dispose()
    {
        _disposed = true;
        Cancel();
    }

    public void Cancel()
    {
        var request = _pending;
        _pending = null;
        request?.Cancel();
    }

    public async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (_disposed) return;
        using var request = new CancellationTokenSource();
        var previous = _pending;
        _pending = request;
        try
        {
            previous?.Cancel();
            request.Token.ThrowIfCancellationRequested();
            await action(request.Token);
        }
        catch (Exception) when (request.IsCancellationRequested)
        {
            // An abandoned read must not show its error on the new document.
        }
        finally
        {
            if (ReferenceEquals(_pending, request)) _pending = null;
        }
    }

    public async Task<bool> LeaveAsync(CancellationToken token)
    {
        if (!await flush()) return false;
        await SuspendAsync(token);
        return true;
    }

    public async Task SuspendAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        await suspend();
        token.ThrowIfCancellationRequested();
    }

    public void Activate(DocumentTab tab, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _pending = null;
        if (state.Tabs.Contains(tab)) state.ActiveTab = tab;
    }

    public void Open(DocumentTab tab, CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            tab.Dispose();
            token.ThrowIfCancellationRequested();
        }
        _pending = null;
        state.OpenTab(tab);
    }
}
