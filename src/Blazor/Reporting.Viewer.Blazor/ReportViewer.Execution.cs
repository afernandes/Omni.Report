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

    /// <summary>Optional host restriction, applied after the built-in URL policy.</summary>
    [Parameter] public Func<string, bool>? AllowHyperlink { get; set; }

    /// <summary>Notifies the host when navigation leaves or returns to the root report.</summary>
    [Parameter] public EventCallback<bool> DetailActiveChanged { get; set; }

    private readonly Stack<ViewerNavigationEntry> _history = new();
    private PreparedReport? _ownedDocument;
    private object? _inputDocument;
    private ReportViewerSource? _inputSource;
    private CancellationTokenSource? _execution;
    private DrawTextPrimitive[] _detailCells = [];
    private ElementReference _backButton;
    private ElementReference _readingArea;
    private bool _focusNavigation;
    private bool _parametersOpen;
    private bool _focusParameterButton;
    private ElementReference _parameterButton;
    private IReadOnlyDictionary<string, object?>? _appliedValues;

    private IPreparedPageSource? ActivePreparedReport => _ownedDocument ?? PreparedReport;
    private bool InteractionBusy => _busy || _execution is not null;

    private bool HasEditableParameters => Source is { } source && source.Parameters.Any(source.IsEditable);
    private bool HasVisibleParameters => HasEditableParameters || Source is { } source &&
        source.Parameters.Any(p => !p.Hidden && source.FixedValues.TryGetValue(p.Name, out var fixedValue) && fixedValue.ShowInDialog);

    private Task RunOrEditAsync()
    {
        if (Source is null || InteractionBusy || _history.Count > 0) return Task.CompletedTask;
        if (HasVisibleParameters && (HasEditableParameters || _source is not null))
        {
            _promptLanguage = _contentLanguage?.ForExecution();
            _promptMessages = Source.PromptMessages(_promptLanguage);
            _parametersOpen = true;
            return Task.CompletedTask;
        }
        return ApplyAsync(Source.StartingValues());
    }

    private void CloseParameters()
    {
        _execution?.Cancel();
        _execution = null;
        _parametersOpen = false;
        _promptLanguage = null;
        _promptMessages = null;
        _focusParameterButton = true;
        _lastError = null;
    }

    private async Task ApplyAsync(IReadOnlyDictionary<string, object?> values)
    {
        if (Source is not { } source || _history.Count > 0) return;
        var bound = source.BindFixedValues(values);
        if (await ExecuteAsync(token =>
        {
            if (Reporting.Parameters.ParameterDependencies.Check(source.Parameters, overrides: bound) is { } problem)
            {
                throw new InvalidOperationException(problem);
            }
            return source.PrepareInLanguageAsync(_parametersOpen ? _promptLanguage : _contentLanguage?.ForExecution(), bound, token);
        }, openDetail: false))
        {
            _appliedValues = bound;
            if (_parametersOpen) CloseParameters();
        }
    }

    private Task OpenCellAsync(ReportDrillthrough target) => OpenDetailAsync is { } open
        ? ExecuteAsync(token => open(Source is { FixedValues.Count: > 0 } source
            ? target with { Parameters = source.BindFixedValues(target.Parameters) } : target, token), openDetail: true)
        : Task.CompletedTask;

    private async Task<bool> ExecuteAsync(Func<CancellationToken, Task<PreparedReport>> prepare, bool openDetail,
        bool changingLanguage = false)
    {
        if (InteractionBusy || _disposed) return false;
        _search.Cancel();
        using var request = new CancellationTokenSource();
        _execution = request;
        _lastError = null;
        try
        {
            var document = await prepare(request.Token) ?? throw new InvalidOperationException("No report was returned.");
            if (request.IsCancellationRequested || _disposed)
            {
                document.Dispose();
                return false;
            }
            if (openDetail)
            {
                _history.Push(new ViewerNavigationEntry(_ownedDocument, _currentPageIndex, _selectedSection, _zoomMode, _zoomPercent, _search));
                _focusNavigation = true;
            }
            else
            {
                _ownedDocument?.Dispose();
            }
            _ownedDocument = document;
            RefreshDocument();
            if (openDetail && _history.Count == 1) await DetailActiveChanged.InvokeAsync(true);
            return true;
        }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested)
            {
                Logger.LogWarning(ex, "Could not prepare the requested report.");
                _lastError = openDetail ? Text("Could not open the detail report. Try again.")
                    : changingLanguage ? Text("Could not change the report language. Try again.")
                    : Text("Could not apply the parameters. Try again.");
            }
            return false;
        }
        finally
        {
            if (ReferenceEquals(_execution, request)) _execution = null;
        }
    }

    private async Task GoBack()
    {
        if (InteractionBusy || !_history.TryPop(out var origin)) return;
        _ownedDocument?.Dispose();
        _ownedDocument = origin.OwnedDocument;
        _zoomMode = origin.Mode;
        _zoomPercent = origin.ZoomPercent;
        RefreshDocument(origin);
        _focusNavigation = true;
        if (_history.Count == 0) await DetailActiveChanged.InvokeAsync(false);
    }

    private void ResetExecution()
    {
        _execution?.Cancel();
        _execution = null;
        _ownedDocument?.Dispose();
        _ownedDocument = null;
        while (_history.TryPop(out var entry)) entry.OwnedDocument?.Dispose();
        _focusNavigation = false;
        _focusParameterButton = false;
        _parametersOpen = false;
        _promptLanguage = null;
        _promptMessages = null;
        _appliedValues = null;
    }

    private int FindBookmark(string link)
    {
        for (int i = 0; i < _sections.Count; i++)
        {
            if (link.AsSpan(1).SequenceEqual(_sections[i].BookmarkId)) return i;
        }
        return -1;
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
        return BlockPosition(b);
    }

    private string BlockPosition(Rectangle b)
    {
        double x = 100d / _displayWidth;
        double y = x * _pageAspectRatio;
        return FormattableString.Invariant($"left:{b.X.ToPixels(_renderDpi) * x}%;top:{b.Y.ToPixels(_renderDpi) * y}%;width:{b.Width.ToPixels(_renderDpi) * x}%;height:{b.Height.ToPixels(_renderDpi) * y}%");
    }
}
