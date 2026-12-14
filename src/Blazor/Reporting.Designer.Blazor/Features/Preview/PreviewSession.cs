using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;

namespace Reporting.Designer.Blazor.Features.Preview;

/// <summary>
/// Owns one Designer's preview on the Blazor dispatcher. Each request keeps its cancellation
/// source alive until its own continuation completes, even if another request supersedes it.
/// </summary>
internal sealed class PreviewSession(DesignerState state) : IDisposable
{
    private CancellationTokenSource? _request;
    private TaskCompletionSource<IReadOnlyDictionary<string, string?>?>? _prompt;
    private PreviewPageCache? _cache;
    private bool _disposed;

    public PreparedReport? Document { get; private set; }
    public IReadOnlyList<byte[]> Pages => _cache is null ? [] : _cache;
    public IReadOnlyList<string> Diagnostics { get; private set; } = [];
    public int CurrentPage { get; set; }
    public int Zoom { get; private set; } = 100;
    public double PixelRatio { get; private set; } = 1;
    public bool IsPreparing => _request is not null;
    public bool IsPrompting => _prompt is not null;
    public CancellationToken? PromptToken => IsPrompting ? _request?.Token : null;

    public void SetZoom(int zoom)
    {
        _cache?.SetScale(PixelRatio * zoom / 100.0);
        Zoom = zoom;
    }

    public Task<IReadOnlyDictionary<string, string?>?> PromptAsync()
    {
        if (_request is null)
            throw new InvalidOperationException("A parameter prompt requires an active preview request.");

        _prompt ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        return _prompt.Task;
    }

    public void CompletePrompt(IReadOnlyDictionary<string, string?>? values)
    {
        var prompt = _prompt;
        _prompt = null;
        prompt?.TrySetResult(values);
    }

    public void CancelPrompt(CancellationToken token)
    {
        if (PromptToken != token) return;
        CancelRequest(_request);
    }

    private void CancelRequest(CancellationTokenSource? request)
    {
        // The prompt continuation owns and disposes the source. Cancel pending reads
        // before waking it, without touching a new prompt opened by a callback.
        var prompt = _prompt;
        _prompt = null;
        try { request?.Cancel(); }
        finally { prompt?.TrySetResult(null); }
    }

    /// <summary>Only the latest request may replace the displayed document or surface a failure.</summary>
    public async Task<PreparedReport?> GenerateAsync(
        Func<CancellationToken, Task<(PreparedReport Document, double PixelRatio)?>> prepare)
    {
        if (_disposed) return null;
        var tab = state.ActiveTab;
        var report = state.Report;
        using var request = new CancellationTokenSource();
        var previous = _request;
        _request = request;

        bool IsCurrent() => !request.IsCancellationRequested && ReferenceEquals(request, _request)
            && ReferenceEquals(tab, state.ActiveTab) && ReferenceEquals(report, state.Report);

        PreparedReport? candidate = null;
        try
        {
            CancelRequest(previous);
            if (!IsCurrent()) return null;
            var result = await prepare(request.Token);
            if (result is null) return null;
            candidate = result.Value.Document;
            if (!IsCurrent()) return null;

            var ratio = result.Value.PixelRatio;
            var cache = new PreviewPageCache(candidate);
            cache.SetScale(ratio * Zoom / 100.0);
            var diagnostics = candidate.Diagnostics.Select(d => d.Message).Distinct().ToArray();

            var replaced = Document;
            Document = candidate;
            candidate = null;
            PixelRatio = ratio;
            _cache = cache;
            Diagnostics = diagnostics;
            CurrentPage = 0;
            replaced?.Dispose();
            return Document;
        }
        catch (Exception) when (!IsCurrent())
        {
            // A late provider error belongs to the abandoned request, not the active tab.
            return null;
        }
        finally
        {
            if (ReferenceEquals(request, _request))
            {
                _request = null;
                CompletePrompt(null);
            }
            candidate?.Dispose();
        }
    }

    public void Reset()
    {
        var request = _request;
        _request = null;
        var document = Document;
        Document = null;
        _cache = null;
        CurrentPage = 0;
        Diagnostics = [];
        document?.Dispose();
        CancelRequest(request);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Reset();
    }
}
