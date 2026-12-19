using Microsoft.Extensions.Logging;
using Reporting.Designer.Blazor.Features.Preview;
using Reporting.Designer.Blazor.Services;
using Reporting.Layout;
using Reporting.Output;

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
    private bool _running;
    private bool _disposed;

    public IReadOnlyList<ExporterDescriptor> Exporters { get; } = registry?.Descriptors.ToArray() ?? [];
    public PrintJob? PendingPrint { get; private set; }
    public bool IsBusy => _running || PendingPrint is not null;
    public string? ExportError { get; private set; }
    public Action? Changed { get; init; }
    public Func<ExporterDescriptor, Exception, Task>? ExportFailed { get; init; }

    public Task ExportAsync(ExporterDescriptor descriptor, bool refresh) =>
        WithDocumentAsync(refresh, async (document, token) =>
        {
            ExportError = null;
            try
            {
                var fileName = OutputFileName.Sanitize(document.Name) + descriptor.FileExtension;
                using var buffer = new MemoryStream();
                await descriptor.Exporter.ExportAsync(document, buffer, cancellationToken: token);
                token.ThrowIfCancellationRequested();
                await download(fileName, descriptor.ContentType, buffer.ToArray(), token);
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                // A provider timeout is a failure. A late failure belongs only to its original preview.
                DesignerLog.ExportFailed(logger, descriptor.Format, error);
                if (!ReferenceEquals(document, preview.Document)) return;
                ExportError = error.Message;
                if (ExportFailed is not null) await ExportFailed(descriptor, error);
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
