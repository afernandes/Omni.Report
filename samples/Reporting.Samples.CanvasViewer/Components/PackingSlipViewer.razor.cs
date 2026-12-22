using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Omni.Localization;
using Reporting.Layout;
using Reporting.Localization;
using Reporting.Viewer.Blazor;

namespace Reporting.Samples.CanvasViewer.Components;

public partial class PackingSlipViewer : IDisposable
{
    private static readonly ReportViewerOptions Options = new() { ShowOutputPageSelector = true, InitialZoomMode = ReportViewerZoomMode.FitPage };

    [Inject] private PackingSlipReport Factory { get; set; } = default!;
    [Inject] private IOptions<DocumentOpenOptions> Settings { get; set; } = default!;
    [Inject] private IOmniLocalizer<ReportResource> Text { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<PackingSlipViewer> Logger { get; set; } = default!;

    private RenderedReport? _report;
    private RepDocPageSource? _package;
    private bool HasDocument => _report is not null || _package is not null;
    private string? _name;
    private string? _error;
    private int _fileKey;
    private CancellationTokenSource? _saving;
    private CancellationTokenSource? _opening;
    private bool Busy => _opening is not null || _saving is not null;
    private int Limit => Settings.Value.MaxBytes;
    private string T(string key, params object[] args) => Text.Format(key, arguments: args);

    private void Generate()
    {
        if (Busy) return;
        _report = Factory.Create();
        _package?.Dispose();
        _package = null;
        _name = _report.Name;
        _error = null;
    }

    private async Task OpenAsync(InputFileChangeEventArgs args)
    {
        if (Busy) return;
        _error = null;
        using var request = new CancellationTokenSource();
        _opening = request;
        try
        {
            var file = args.File;
            int limit = Limit;
            if (file.Size > limit)
            {
                _error = T("This file exceeds the limit of {0:N0} bytes.", limit);
                return;
            }
            if (!file.Name.EndsWith(".repdoc", StringComparison.OrdinalIgnoreCase))
            {
                _error = T("Choose a .repdoc file.");
                return;
            }

            var token = request.Token;
            await using var stream = file.OpenReadStream(limit, token);
            var limits = new RepDocLimits { MaxBytes = limit };
            RepDocPageSource? candidate = await RenderedReportFile.OpenUploadAsync(stream, limits, token);
            try
            {
                token.ThrowIfCancellationRequested();
                if (candidate.PageCount == 0)
                {
                    _error = T("This report has no pages.");
                    return;
                }
                candidate.Validate([0], token);
                _package?.Dispose();
                _package = candidate;
                candidate = null;
                _report = null;
                _name = file.Name;
            }
            finally
            {
                candidate?.Dispose();
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (request.IsCancellationRequested) return;
            Logger.LogWarning(ex, "Failed to open a report document.");
            _error = ex is InvalidDataException
                ? T("Invalid .repdoc file or unsupported version. Choose a version 4 document within the size limits.")
                : T("Could not open the document. Try again.");
        }
        finally
        {
            if (_opening == request)
            {
                _opening = null;
                _fileKey++;
            }
        }
    }

    private async Task SaveAsync()
    {
        if (Busy || !HasDocument) return;
        using var request = new CancellationTokenSource();
        _saving = request;
        _error = null;
        var token = request.Token;
        var package = _package;
        var report = _report;
        var limits = new RepDocLimits { MaxBytes = Limit };
        try
        {
            await using var buffer = ViewerOutputStorage.Create();
            await Task.Run(() =>
            {
                if (package is not null)
                    RenderedReportFile.SavePackage(package, buffer, limits, token);
                else
                    RenderedReportFile.SavePackage(report!, buffer, limits, token);
            }, token);
            token.ThrowIfCancellationRequested();
            buffer.Position = 0;
            using var download = new DotNetStreamReference(buffer, leaveOpen: true);
            await Js.InvokeVoidAsync("omniViewer.download", token, "report.repdoc", "application/octet-stream", download);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (JSDisconnectedException) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Logger.LogWarning(ex, "Failed to save a report document.");
            _error = T("Could not save the document. Try again.");
        }
        finally
        {
            _saving = null;
        }
    }

    private void Cancel()
    {
        _saving?.Cancel();
        _opening?.Cancel();
        _opening = null;
        _fileKey++;
    }

    public void Dispose()
    {
        _saving?.Cancel();
        _opening?.Cancel();
        _package?.Dispose();
    }
}
