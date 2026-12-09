using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    /// <summary>Optional host service for editing parameters and preparing a new root document.</summary>
    [Parameter] public ReportViewerSource? Source { get; set; }

    /// <summary>Opens an authorized detail report. The viewer owns each new prepared document returned by the host.</summary>
    [Parameter] public Func<ReportDrillthrough, CancellationToken, Task<PreparedReport>>? OpenDetailAsync { get; set; }

    private readonly Stack<ViewerNavigationEntry> _history = new();
    private PreparedReport? _ownedDocument;
    private object? _inputDocument;
    private ReportViewerSource? _inputSource;
    private CancellationTokenSource? _execution;
    private DrawTextPrimitive[] _detailCells = [];
    private ElementReference _backButton;
    private ElementReference _readingArea;
    private bool _focusNavigation;

    private PreparedReport? ActivePreparedReport => _ownedDocument ?? PreparedReport;
    private bool InteractionBusy => _busy || _execution is not null;

    private Task ApplyAsync(IReadOnlyDictionary<string, object?> values) =>
        Source is { } source && _history.Count == 0
            ? ExecuteAsync(token => source.PrepareAsync(values, token), openDetail: false)
            : Task.CompletedTask;

    private Task OpenCellAsync(ReportDrillthrough target) => OpenDetailAsync is { } open
        ? ExecuteAsync(token => open(target, token), openDetail: true) : Task.CompletedTask;

    private async Task ExecuteAsync(Func<CancellationToken, Task<PreparedReport>> prepare, bool openDetail)
    {
        if (InteractionBusy || _disposed) return;
        using var request = new CancellationTokenSource();
        _execution = request;
        _lastError = null;
        try
        {
            var document = await prepare(request.Token) ?? throw new InvalidOperationException("No report was returned.");
            if (request.IsCancellationRequested || _disposed)
            {
                document.Dispose();
                return;
            }
            if (openDetail)
            {
                _history.Push(new ViewerNavigationEntry(_ownedDocument, _currentPageIndex, _selectedSection, _zoomMode, _zoomPercent));
                _focusNavigation = true;
            }
            else
            {
                _ownedDocument?.Dispose();
            }
            _ownedDocument = document;
            RefreshDocument();
        }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested)
            {
                Logger.LogWarning(ex, "Could not prepare the requested report.");
                _lastError = openDetail ? Text("Could not open the detail report. Try again.")
                    : Text("Could not apply the parameters. Try again.");
            }
        }
        finally
        {
            if (ReferenceEquals(_execution, request)) _execution = null;
        }
    }

    private void GoBack()
    {
        if (InteractionBusy || !_history.TryPop(out var origin)) return;
        _ownedDocument?.Dispose();
        _ownedDocument = origin.OwnedDocument;
        _zoomMode = origin.Mode;
        _zoomPercent = origin.ZoomPercent;
        RefreshDocument(origin);
        _focusNavigation = true;
    }

    private void ResetExecution()
    {
        _execution?.Cancel();
        _execution = null;
        _ownedDocument?.Dispose();
        _ownedDocument = null;
        while (_history.TryPop(out var entry)) entry.OwnedDocument?.Dispose();
        _focusNavigation = false;
    }

    private string? CellPosition(DrawTextPrimitive cell)
    {
        var b = cell.Bounds;
        if (cell.ClipBounds is Rectangle clip)
        {
            var left = b.X > clip.X ? b.X : clip.X;
            var top = b.Y > clip.Y ? b.Y : clip.Y;
            var right = b.Right < clip.Right ? b.Right : clip.Right;
            var bottom = b.Bottom < clip.Bottom ? b.Bottom : clip.Bottom;
            if (right <= left || bottom <= top) return null;
            b = new Rectangle(left, top, right - left, bottom - top);
        }
        double x = 100d / _displayWidth;
        double y = x * _pageAspectRatio;
        return FormattableString.Invariant($"left:{b.X.ToPixels(_renderDpi) * x}%;top:{b.Y.ToPixels(_renderDpi) * y}%;width:{b.Width.ToPixels(_renderDpi) * x}%;height:{b.Height.ToPixels(_renderDpi) * y}%");
    }
}
