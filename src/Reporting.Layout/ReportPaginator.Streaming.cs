using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Reporting.Layout;

public sealed partial class ReportPaginator
{
    /// <summary>Emits completed pages with one buffered page of backpressure. Sequential listings read provider rows as they paginate.
    /// Reports that require a snapshot or counting pass complete that work before emitting pages.
    /// Breaking enumeration cancels and joins the worker, releasing pending pages and provider resources.
    /// Requires a threaded host. Browser runtimes are rejected because blocking the producer on
    /// backpressure can prevent a single-threaded consumer from making progress.
    /// Use <see cref="PrepareAsync"/> for random access and definition diagnostics.</summary>
    public IAsyncEnumerable<RenderedPage> StreamPagesAsync(PaginationRequest request, CancellationToken cancellationToken = default)
        => StreamCoreAsync(request, null, cancellationToken);

    /// <summary>Publishes bounded diagnostics once after successful consumption of the complete stream.</summary>
    public IAsyncEnumerable<RenderedPage> StreamPagesWithDiagnosticsAsync(PaginationRequest request,
        Action<IReadOnlyList<PaginationDiagnostic>> completed, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(completed);
        return StreamCoreAsync(request, completed, cancellationToken);
    }

    private async IAsyncEnumerable<RenderedPage> StreamCoreAsync(PaginationRequest request,
        Action<IReadOnlyList<PaginationDiagnostic>>? completed,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.StrictBarcodes)
        {
            using var prepared = await PrepareAsync(request, cancellationToken: cancellationToken).ConfigureAwait(false);
            for (int index = 0; index < prepared.PageCount; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return prepared.GetPage(index, cancellationToken);
            }
            completed?.Invoke(prepared.Diagnostics);
            yield break;
        }
        if (OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("Progressive pagination requires a threaded host; use PrepareAsync or PaginateAsync in browser runtimes.");
        }
        cancellationToken.ThrowIfCancellationRequested();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var channel = Channel.CreateBounded<RenderedPage>(new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.Wait
        });
        // Only this worker blocks on a full channel; the consuming UI/event loop stays asynchronous.
        IReadOnlyList<PaginationDiagnostic> diagnostics = [];
        var worker = Task.Run(async () =>
        {
            try
            {
                var run = CreateSession(request, page =>
                    channel.Writer.WriteAsync(page, lifetime.Token).AsTask().GetAwaiter().GetResult());
                diagnostics = (await run.ExecuteAsync(request, lifetime.Token).ConfigureAwait(false)).Diagnostics;
                channel.Writer.TryComplete();
            }
            catch (Exception exception) { channel.Writer.TryComplete(exception); }
        }, CancellationToken.None);
        try
        {
            await foreach (var page in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
                yield return page;
        }
        finally
        {
            await lifetime.CancelAsync().ConfigureAwait(false);
            await worker.ConfigureAwait(false);
        }
        completed?.Invoke(diagnostics);
    }
}
