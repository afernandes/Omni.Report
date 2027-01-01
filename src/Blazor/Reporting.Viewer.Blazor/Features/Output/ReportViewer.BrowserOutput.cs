using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Paper;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    [Parameter] public EventCallback<ReportExportingEventArgs> OnExporting { get; set; }
    [Parameter] public EventCallback<PdfExportingEventArgs> OnPdfExporting { get; set; }

    /// <summary>Receives a borrowed stream before browser download. Set HandledByHost to replace delivery.</summary>
    [Parameter] public EventCallback<ReportExportStreamEventArgs> OnExportStream { get; set; }

    private CancellationTokenSource? _browserOutput;
    private string? _outputStatus;
    private string? _transferId;
    private int? _outputPercent;
    private bool _generatingPdf;

    private async Task CancelOutputAsync()
    {
        _browserOutput?.Cancel();
        if (_transferId is not { } id) return;
        try
        {
            await Js.InvokeVoidAsync("omniViewer.cancelOutput", id);
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or OperationCanceledException)
        {
            Logger.LogDebug(ex, "Browser transfer is no longer available.");
        }
    }

    private Task PrintInBrowserAsync(PaperMode paper)
    {
        var title = PrintOptions?.DocumentName ?? ActivePreparedReport?.Name ?? GetOutputReport().Name;
        return RunBrowserOutputAsync("pdf", PdfFactory.CreatePrintPdf(title), PrintRange, title, paper: paper);
    }

    private Task RunExportAsync(string extension, IReportExporter exporter) =>
        RunBrowserOutputAsync(extension, exporter, OutputRange, null);

    private async Task RunBrowserOutputAsync(string extension, IReportExporter exporter, PageRange? range,
        string? printTitle, ExcelExportJob? excel = null, bool protect = false,
        PaperMode paper = PaperMode.UseDocumentSettings)
    {
        if (excel?.Analysis is null && exporter is not IPageReportExporter && !FitsOutputBudget(range)) return;
        var source = _source;
        var format = extension.ToUpperInvariant();
        var prepared = ActivePreparedReport;
        var report = Report;
        var signed = exporter as ISignedPdfExporter;
        var fileName = SafeFileName(prepared?.Name ?? report?.Name ?? "report") + (signed is null ? "." : "-signed.") + extension;
        var streamCallback = OnExportStream;
        var bytesCallback = OnExported;
        bool started = false;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(excel?.CancellationToken ?? default);
        var token = cancellation.Token;
        _browserOutput = cancellation;
        _busy = true;
        _lastError = null;
        _outputStatus = signed is null ? Text("Preparing {0}…", format) : Text("Authorizing and signing PDF…");
        StateHasChanged();
        try
        {
            var policy = exporter.Format.Equals("pdf", StringComparison.OrdinalIgnoreCase)
                ? Services.GetService<IPdfDownloadPolicy>() : null;
            if (printTitle is not null && policy is not null)
            {
                exporter = await policy.PrepareAsync(exporter, prepared?.Name ?? report!.Name,
                    PageCount, range, null, token, PdfPurpose.Print);
                token.ThrowIfCancellationRequested();
                if (!ReferenceEquals(source, _source)) return;
            }
            if (printTitle is null)
            {
                var operation = await ReportExportPreparation.PrepareAsync(exporter,
                    prepared?.Name ?? report?.Name ?? "report", fileName, PageCount, range,
                    OnExporting, OnPdfExporting, token, policy, _protectionDialog, protect);
                if (operation is null || !ReferenceEquals(source, _source)) return;
                (exporter, fileName) = operation;
                signed = exporter as ISignedPdfExporter;
            }
            using var output = ViewerOutputStorage.Create();
            if (excel?.Analysis is { } analysis)
            {
                await excel.Exporter.ExportAnalysisAsync(analysis, output, token);
            }
            else
            {
                await GenerateAsync(exporter, prepared, report, range, output, token, paper);
            }
            token.ThrowIfCancellationRequested();
            output.Position = 0;
            _outputPercent = null;
            if (printTitle is null && streamCallback.HasDelegate)
            {
                _outputStatus = Text("Delivering file to application…");
                StateHasChanged();
                var delivery = new ReportExportStreamEventArgs(extension, fileName, exporter.ContentType, output, token);
                await streamCallback.InvokeAsync(delivery);
                token.ThrowIfCancellationRequested();
                if (delivery.HandledByHost) return;
                output.Position = 0;
            }

            // Only the legacy callback requires a retained byte array.
            byte[]? bytes = null;
            if (printTitle is null && bytesCallback.HasDelegate)
            {
                bytes = new byte[checked((int)output.Length)];
                await output.ReadExactlyAsync(bytes, token);
                output.Position = 0;
            }

            if (printTitle is not null)
            {
                BeginTransfer(Text("Opening print preview…"));
                await using var module = await Js.InvokeAsync<IJSObjectReference>(
                    "import", token, "./_content/Reporting.Viewer.Blazor/reporting-print.js");
                using var stream = new DotNetStreamReference(output, leaveOpen: true);
                await module.InvokeVoidAsync("printPdf", token, stream, printTitle, _transferId, _root);
                return;
            }

            BeginTransfer(Text("Downloading {0}…", format));
            if (excel is not null) _transferId = excel.TransferId;
            started = await TryStartDownloadAsync(fileName, exporter.ContentType, output, token);
            _transferId = _outputStatus = null;
            token.ThrowIfCancellationRequested();
            ReportExportEventArgs? exported = null;
            if (bytes is not null)
            {
                exported = new ReportExportEventArgs(extension, fileName, bytes) { BrowserDownloadStarted = started };
                await bytesCallback.InvokeAsync(exported);
            }
            if (!started && exported?.HandledByHost != true && ReferenceEquals(source, _source))
            {
                _lastError = signed is not null ? Text("Signed PDF download failed. Check the operation before signing again.")
                    : Text("The {0} download could not start. Select {0} again to retry.", format);
            }
        }
        catch (Exception ex) when (signed is not null && (!token.IsCancellationRequested || ex is not OperationCanceledException))
        {
            if (ReferenceEquals(source, _source)) _lastError = Text(signed.FailureMessage(ex));
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            // The user cancelled or the viewer was removed.
        }
        catch (Exception) when (printTitle is not null && Services.GetService<IPdfDownloadPolicy>() is not null)
        {
            if (ReferenceEquals(source, _source)) _lastError = Text("Could not prepare the export. Check the settings and try again.");
        }
        catch (Exception ex) when (printTitle is null)
        {
            Logger.LogWarning(ex, "Could not complete the {Format} export.", format);
            if (ReferenceEquals(source, _source))
            {
                _lastError = started
                    ? Text("The {0} download started, but the application could not finish processing the export.", format)
                    : Text("Could not complete the {0} export. Select {0} again to retry.", format);
            }
        }
        finally
        {
            _transferId = _outputStatus = null;
            _outputPercent = null;
            _protectionDialog?.Finish();
            _browserOutput = null;
            _busy = false;
            if (!_disposed) StateHasChanged();
        }
    }

    private void BeginTransfer(string status)
    {
        _outputStatus = status;
        _transferId = Guid.NewGuid().ToString("N");
        StateHasChanged();
    }

    private async Task<bool> TryStartDownloadAsync(string fileName, string contentType, Stream output,
        CancellationToken token)
    {
        using var stream = new DotNetStreamReference(output, leaveOpen: true);
        try
        {
            await Js.InvokeVoidAsync("omniViewer.download", token, fileName, contentType, stream, _transferId, _root);
            return true;
        }
        catch (Exception ex) when (ex is JSException or OperationCanceledException or InvalidOperationException)
        {
            token.ThrowIfCancellationRequested();
            Logger.LogWarning(ex, "Could not start the browser download for {FileName}.", fileName);
            return false;
        }
    }

    private async Task GenerateAsync(IReportExporter exporter, IPreparedPageSource? prepared, RenderedReport? report,
        PageRange? range, Stream output, CancellationToken token, PaperMode paper)
    {
        if (exporter is IPageReportExporter pdf && string.Equals(exporter.Format, "pdf", StringComparison.OrdinalIgnoreCase))
        {
            // Acquire the lease on the renderer thread before the host can replace the source.
            if (prepared is not null && range?.To > prepared.PageCount)
                throw new ArgumentOutOfRangeException(nameof(range));

            using var reader = prepared?.OpenPages(range is { } selection
                ? Enumerable.Range(selection.From - 1, selection.Count) : null, token);
            var name = prepared?.Name ?? report!.Name;
            IReadOnlyList<RenderedPage> pages = reader is not null ? reader : report!.Pages;
            var progress = new Progress<int>(value =>
            {
                if (_disposed || _browserOutput?.Token != token || !_generatingPdf || token.IsCancellationRequested)
                    return;
                _outputPercent = value;
                StateHasChanged();
            });
            var tracked = new PdfProgressPages(pages, prepared is null ? range : null, progress, paper);
            _generatingPdf = true;
            try
            {
                if (OperatingSystem.IsBrowser())
                    await pdf.ExportPagesAsync(name, tracked, output, token);
                else
                    await Task.Run(() => pdf.ExportPagesAsync(name, tracked, output, token), token);
            }
            finally
            {
                _generatingPdf = false;
            }
            return;
        }

        if (paper != PaperMode.UseDocumentSettings)
        {
            if (!FitsOutputBudget(range)) throw new InvalidOperationException("Selection exceeds output budget.");
            using var reader = prepared?.OpenPages(range is { } selection
                ? Enumerable.Range(selection.From - 1, selection.Count) : null, token);
            IEnumerable<RenderedPage> pages = reader is not null ? reader : report!.Pages;
            if (reader is null && range is { } subset) pages = pages.Skip(subset.From - 1).Take(subset.Count);
            var projected = new RenderedReport(prepared?.Name ?? report!.Name,
                pages.Select(page => page.ForPaper(paper)).ToArray())
            {
                Diagnostics = prepared is null ? report!.Diagnostics : prepared.Diagnostics,
                Globalization = prepared is null ? report!.Globalization : prepared.Globalization
            };
            await exporter.ExportAsync(projected, output, token);
            return;
        }
        if (prepared is not null) await exporter.ExportAsync(prepared, output, range, token);
        else if (range is { } selected) await exporter.ExportAsync(report!, output, selected, token);
        else await exporter.ExportAsync(report!, output, token);
    }

    private static string SafeFileName(string source)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(source.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "report" : sanitized;
    }
}
