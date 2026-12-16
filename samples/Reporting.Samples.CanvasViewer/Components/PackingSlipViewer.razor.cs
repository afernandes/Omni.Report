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
    private static readonly ReportViewerOptions Options = new() { InitialZoomMode = ReportViewerZoomMode.FitPage };

    [Inject] private PackingSlipReport Factory { get; set; } = default!;
    [Inject] private IOptions<DocumentOpenOptions> Settings { get; set; } = default!;
    [Inject] private IOmniLocalizer<ReportResource> Text { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<PackingSlipViewer> Logger { get; set; } = default!;

    private RenderedReport? _report;
    private string? _name;
    private string? _error;
    private int _fileKey;
    private bool _saving;
    private CancellationTokenSource? _opening;
    private bool Busy => _opening is not null || _saving;
    private int Limit => Settings.Value.MaxBytes;
    private string T(string key, params object[] args) => Text.Format(key, arguments: args);

    private void Generate()
    {
        if (Busy) return;
        _report = Factory.Create();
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
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, token);
            buffer.Position = 0;
            // The v1 reader is synchronous. Keep the interactive circuit available for cancellation.
            var document = await Task.Run(() => RenderedReportFile.Load(buffer, limit), token);
            token.ThrowIfCancellationRequested();
            if (document.PageCount == 0)
            {
                _error = T("This report has no pages.");
                return;
            }
            _report = document;
            _name = file.Name;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (request.IsCancellationRequested) return;
            Logger.LogWarning(ex, "Failed to open a report document.");
            _error = ex is InvalidDataException
                ? T("Invalid .repdoc file or unsupported version. Choose a version 1 document.")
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
        if (Busy || _report is null) return;
        _saving = true;
        _error = null;
        try
        {
            using var buffer = new MemoryStream();
            RenderedReportFile.Save(_report, buffer);
            await Js.InvokeVoidAsync("omniViewer.download", "report.repdoc", "application/octet-stream", buffer.ToArray());
        }
        catch (JSDisconnectedException) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Logger.LogWarning(ex, "Failed to save a report document.");
            _error = T("Could not save the document. Try again.");
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel()
    {
        _opening?.Cancel();
        _opening = null;
        _fileKey++;
    }

    public void Dispose() => _opening?.Cancel();
}
