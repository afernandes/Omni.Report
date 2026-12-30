using Microsoft.Extensions.Logging;
using Reporting.Designer.Blazor.Features.Preview;
using Reporting.Designer.Blazor.Services;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Viewer.Blazor;

namespace Reporting.Designer.Blazor.Features.Output;

/// <summary>Serializes output on one Designer dispatcher. The preview owns the document.</summary>
internal sealed class DesignerOutputSession(
    PreviewSession preview,
    IExporterRegistry? registry,
    Func<Task<PreparedReport?>> prepare,
    Func<IDesignerPrintService> printer,
    Func<string, string, byte[], CancellationToken, Task> download,
    ILogger logger) : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _signing;
    public void CancelSigning() => _signing?.Cancel();
    public Func<string, string> Localize { get; init; } = key => key;
    private bool _running;
    private bool _disposed;

    public IReadOnlyList<ExporterDescriptor> Exporters { get; } = registry?.Descriptors.ToArray() ?? [];
    public PrintJob? PendingPrint { get; private set; }
    public bool IsBusy => _running || PendingPrint is not null;
    public string? ExportError { get; private set; }
    public Func<IReportExporter, PreparedReport, string, PageRange?, CancellationToken,
        Task<ReportExportPreparation?>>? PrepareExport
    { get; init; }
    public Action? Changed { get; init; }
    public Func<ExporterDescriptor, Exception, Task>? ExportFailed { get; init; }

    public Task ExportAsync(ExporterDescriptor descriptor, bool refresh) =>
        WithDocumentAsync(refresh, async (document, token) =>
        {
            ExportError = null;
            var signed = descriptor.Exporter as ISignedPdfExporter;
            using var cancellation = signed is null && descriptor.Format != "pdf" ? null : CancellationTokenSource.CreateLinkedTokenSource(token);
            var preparing = true;
            var protectedDownload = false;
            _signing = cancellation;
            token = cancellation?.Token ?? token;
            try
            {
                var fileName = OutputFileName.Sanitize(document.Name) + (signed is null ? "" : "-signed") + descriptor.FileExtension;
                var exporter = descriptor.Exporter;
                if (PrepareExport is not null)
                {
                    var operation = await PrepareExport(exporter, document, fileName, null, token);
                    if (operation is null || !ReferenceEquals(document, preview.Document)) return;
                    protectedDownload = descriptor.Format == "pdf" && operation.Exporter is IProtectedPdfExporter;
                    (exporter, fileName) = operation;
                    signed = exporter as ISignedPdfExporter;
                }
                preparing = false;
                using var buffer = new MemoryStream();
                if (protectedDownload)
                {
                    using var pages = document.OpenPages(cancellationToken: token);
                    await Task.Run(() => ((IProtectedPdfExporter)exporter).ExportPagesAsync(document.Name, pages, buffer, token), token);
                }
                else if (signed is null)
                {
                    await exporter.ExportAsync(document, buffer, cancellationToken: token);
                }
                else
                {
                    using var pages = document.OpenPages(cancellationToken: token);
                    await Task.Run(() => signed.ExportPagesAsync(document.Name, pages, buffer, token), token);
                }
                token.ThrowIfCancellationRequested();
                await download(fileName, descriptor.ContentType, buffer.ToArray(), token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The user cancelled or closed the preview.
            }
            catch (Exception error) when (!token.IsCancellationRequested || signed is not null)
            {
                if (preparing || protectedDownload)
                    error = new InvalidOperationException(Localize("Could not prepare the export. Check the settings and try again."));
                else if (signed is not null)
                    error = new InvalidOperationException(Localize(signed.FailureMessage(error)));
                // A provider timeout is a failure. A late failure belongs only to its original preview.
                DesignerLog.ExportFailed(logger, descriptor.Format, error);
                if (!ReferenceEquals(document, preview.Document)) return;
                ExportError = error.Message;
                if (ExportFailed is not null) await ExportFailed(descriptor, error);
            }
            finally
            {
                _signing = null;
            }
        });

    public Task RequestPrintAsync(bool refresh) =>
        WithDocumentAsync(refresh, (document, _) =>
        {
            PendingPrint = new(document);
            return Task.CompletedTask;
        });

    internal Task WithDocumentAsync(bool refresh, Func<PreparedReport, CancellationToken, Task> consume)
    {
        if (IsBusy || _disposed || (!refresh && preview.IsPreparing)) return Task.CompletedTask;
        return RunAsync(async token =>
        {
            var document = refresh ? await prepare() : preview.Document;
            if (token.IsCancellationRequested || document is null || preview.IsPreparing ||
                !ReferenceEquals(document, preview.Document))
            {
                return;
            }
            await consume(document, token);
        });
    }

    public Task ConfirmPrintAsync(PrintJob job, PrintRequest request)
    {
        if (_disposed || _running || !ReferenceEquals(job, PendingPrint) ||
            !ReferenceEquals(job.Document, preview.Document) || preview.IsPreparing)
        {
            return Task.CompletedTask;
        }

        return RunAsync(async token =>
        {
            try
            {
                await printer().PrintPreparedAsync(job.Document, request, token);
                ClosePrint(job);
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                DesignerLog.PrintFailed(logger, error);
                // Keep the original dialog open for correction and retry.
                if (ReferenceEquals(job, PendingPrint)) throw;
            }
        });
    }

    public void ClosePrint(PrintJob job)
    {
        if (ReferenceEquals(job, PendingPrint)) PendingPrint = null;
    }

    public void Reset()
    {
        // An exporter already reading pages can finish under the original filename.
        PendingPrint = null;
        ExportError = null;
    }

    private async Task RunAsync(Func<CancellationToken, Task> execute)
    {
        var token = _lifetime.Token;
        _running = true;
        try
        {
            Changed?.Invoke();
            token.ThrowIfCancellationRequested();
            await execute(token);
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            // The Designer was disposed while a host operation was in flight.
        }
        finally
        {
            _running = false;
            if (!_disposed) Changed?.Invoke();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Reset();
        try { _lifetime.Cancel(); }
        finally { _lifetime.Dispose(); }
    }
}
