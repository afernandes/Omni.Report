using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Reporting.Viewer.Blazor;

public partial class ViewerThumbnails : IAsyncDisposable
{
    private const int RowHeight = 166;
    [Parameter, EditorRequired] public int Count { get; set; }
    [Parameter, EditorRequired] public int Current { get; set; }
    [Parameter, EditorRequired] public Func<int, string> Load { get; set; } = default!;
    [Parameter] public EventCallback<int> Choose { get; set; }
    [Parameter] public EventCallback<int> Invalidate { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<ViewerThumbnails> Logger { get; set; } = default!;

    private readonly Dictionary<int, string> _images = [];
    private readonly HashSet<int> _failed = [];
    private CancellationTokenSource? _pending;
    private ViewerText _text = default!;
    private ElementReference _list;
    private DotNetObjectReference<ViewerThumbnails>? _self;
    private IJSObjectReference? _module;
    private int _start;
    private int _end;
    private int _selected = -1;
    private bool _disposed;

    protected override void OnInitialized() => _text = new ViewerText(Services);
    private string T(string key, params object[] args) => _text.Get(key, args);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                var module = await Js.InvokeAsync<IJSObjectReference>(
                    "import", "./_content/Reporting.Viewer.Blazor/Features/Thumbnails/ViewerThumbnails.razor.js");
                if (_disposed)
                {
                    await module.DisposeAsync();
                    return;
                }
                _module = module;
                _self = DotNetObjectReference.Create(this);
                _selected = Current;
                await module.InvokeVoidAsync("mount", _list, _self, Count, RowHeight, Current);
            }
            else if (_module is not null && _selected != Current)
            {
                _selected = Current;
                await _module.InvokeVoidAsync("reveal", _list, Current);
            }
        }
        catch (JSDisconnectedException) { }
    }

    [JSInvokable]
    public async Task ShowWindowAsync(int first, int length)
    {
        if (_disposed || first < 0 || first >= Count || length < 0) return;
        int end = first + Math.Min(Math.Min(length, 24), Count - first);
        if (first == _start && end == _end) return;
        _start = first;
        _end = end;
        _pending?.Cancel();
        foreach (int index in _images.Keys.Where(i => i < first || i >= end).ToArray()) _images.Remove(index);
        _failed.RemoveWhere(i => i < first || i >= end);
        StateHasChanged();
        if (first == end) return;

        using var request = new CancellationTokenSource();
        _pending = request;
        try
        {
            // Let rapid scrolling settle. Custom renderers need not be thread-safe.
            await Task.Delay(45, request.Token);
            for (int i = first; i < end; i++)
            {
                request.Token.ThrowIfCancellationRequested();
                if (_images.ContainsKey(i) || _failed.Contains(i)) continue;
                RenderThumbnail(i);
                StateHasChanged();
                await Task.Delay(1, request.Token);
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally
        {
            if (_pending == request) _pending = null;
        }
    }

    private void RenderThumbnail(int index)
    {
        try
        {
            _images[index] = Load(index);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Logger.LogWarning(ex, "Could not render thumbnail for page {Page}.", index + 1);
            _failed.Add(index);
        }
    }

    private async Task ImageFailed(int index)
    {
        if (!_images.Remove(index)) return;
        _failed.Add(index);
        await Invalidate.InvokeAsync(index);
    }

    private void Retry(int index)
    {
        if (_failed.Remove(index)) RenderThumbnail(index);
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _pending?.Cancel();
        _images.Clear();
        _self?.Dispose();
        if (_module is null) return;
        try
        {
            await _module.InvokeVoidAsync("unmount", _list);
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
    }
}
