#if SERVICE_PROBE
using System.ServiceProcess;

internal sealed class QueueService(string folder) : ServiceBase
{
    private readonly CancellationTokenSource _stop = new();
    private Task _execution = Task.CompletedTask;

    protected override void OnStart(string[] args) =>
        _execution = Task.Run(() => ProtectionQueue.RunAsync(folder, _stop.Token));

    protected override void OnStop()
    {
        _stop.Cancel();
        try
        {
            _execution.GetAwaiter().GetResult();
        }
        finally
        {
            _stop.Dispose();
        }
    }

    // Exercise the real callbacks without installing a service or requiring elevation.
    public async Task RunLifecycleAsync()
    {
        OnStart([]);
        try
        {
            await _execution;
        }
        finally
        {
            OnStop();
        }
    }
}
#endif
