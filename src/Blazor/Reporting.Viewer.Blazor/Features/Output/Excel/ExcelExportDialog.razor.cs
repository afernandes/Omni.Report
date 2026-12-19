using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Output;

namespace Reporting.Viewer.Blazor;

/// <summary>Shared, per-request workbook options for the Viewer and Designer.</summary>
public partial class ExcelExportDialog : IDisposable
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>Host exporter with immutable defaults.</summary>
    [Parameter, EditorRequired] public IExcelExporter Exporter { get; set; } = default!;
    /// <summary>Number of available layout pages.</summary>
    [Parameter] public int PageCount { get; set; }
    /// <summary>One-based current page.</summary>
    [Parameter] public int CurrentPage { get; set; } = 1;
    /// <summary>Initial selection from the output toolbar.</summary>
    [Parameter] public PageRange? InitialRange { get; set; }
    /// <summary>Optional analysis approved by the application.</summary>
    [Parameter] public ExcelAnalysis? Analysis { get; set; }
    /// <summary>Handles the confirmed request while the dialog displays progress.</summary>
    [Parameter] public EventCallback<ExcelExportJob> OnExport { get; set; }
    /// <summary>Removes this dialog from the component tree.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    private readonly string _title = $"excel-{Guid.NewGuid():N}";
    private ElementReference _dialog;
    private ViewerText _text = default!;
    private CancellationTokenSource? _operation;
    private bool _data, _filter, _freeze, _split, _disposed;
    private int? _group;
    private long? _rows;
    private string _scope = "all";
    private string _range = "";
    private string T(string key, params object[] args) => _text.Get(key, args);
    private string ProgressText => _rows switch
    {
        null => T("Preparing workbook…"),
        1 => T("1 row written"),
        _ => T("{0:N0} rows written", _rows.Value)
    };

    private bool Invalid => !_data && _scope == "range" &&
        (!PageRange.TryParse(_range, out var pages) || pages.To > PageCount);

    protected override void OnInitialized()
    {
        _text = new ViewerText(Services);
        (_split, _freeze, _filter) = Exporter.Defaults;
        _group = Analysis?.GroupColumn;
        _range = $"1-{PageCount}";
        if (InitialRange is { } pages)
        {
            _scope = pages.Count == 1 && pages.From == CurrentPage ? "current" : "range";
            _range = $"{pages.From}-{pages.To}";
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender) await Js.InvokeVoidAsync("omniViewer.openExcelDialog", _dialog);
    }

    private async Task SubmitAsync()
    {
        if (Invalid || _operation is not null || (_data && Analysis is null)) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        PageRange? pages = _data ? null : _scope switch
        {
            "current" => PageRange.Single(CurrentPage),
            "range" => PageRange.Parse(_range),
            _ => null
        };
        IProgress<long> progress = new Progress<long>(count =>
        {
            if (_disposed || _operation != operation) return;
            _rows = count;
            StateHasChanged();
        });
        try
        {
            var exporter = Exporter.Configure(new(_split, _freeze, _filter)
            {
                FirstPage = pages?.From ?? 1
            }, progress.Report);
            await OnExport.InvokeAsync(new ExcelExportJob(exporter, pages,
                _data ? Analysis!.Select(_group) : null, operation.Token, _title));
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
        finally
        {
            _operation = null;
            if (!_disposed) await OnClose.InvokeAsync();
        }
    }

    private async Task CancelAsync()
    {
        if (_operation is null)
        {
            await OnClose.InvokeAsync();
            return;
        }
        _operation.Cancel();
        try { await Js.InvokeVoidAsync("omniViewer.cancelOutput", _title); }
        catch (JSDisconnectedException) { }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _operation?.Cancel();
    }
}
