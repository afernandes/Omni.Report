using Microsoft.Extensions.Logging.Abstractions;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Features.Output;
using Reporting.Designer.Blazor.Features.Preview;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Output.Pdf;
using Reporting.Viewer.Blazor;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DesignerOutputSessionTests : IDisposable
{
    private readonly PreviewSession _preview = new(new DesignerState());
    private readonly RecordingDesignerPrinter _printer = new();
    private readonly DeferredPageExporter _exporter = new();
    private readonly DesignerOutputSession _output;
    private int _downloads;
    private int _preparations;
    private Exception? _downloadError;

    public DesignerOutputSessionTests()
    {
        _output = new(_preview, new ExporterRegistry([], [_exporter]), () =>
        {
            _preparations++;
            return Task.FromResult<PreparedReport?>(null);
        }, () => _printer, (_, _, _, _) =>
        {
            if (_downloadError is not null) throw _downloadError;
            _downloads++;
            return Task.CompletedTask;
        }, NullLogger.Instance);
    }

    [Fact]
    public async Task ExportAsync_PreparedPreview_UsesFileSettingsOnlyOnce()
    {
        await ShowAsync(_preview, "Invoice");
        var downloads = new List<(string Name, string Content)>();
        using var session = new DesignerOutputSession(_preview, new ExporterRegistry([], [new SkiaPdfExporter()]),
            () => throw new InvalidOperationException(), () => _printer, (name, _, bytes, _) =>
            {
                downloads.Add((name, System.Text.Encoding.ASCII.GetString(bytes)));
                return Task.CompletedTask;
            }, NullLogger.Instance)
        {
            PrepareExport = (exporter, _, _, _, _) =>
            {
                var callback = Microsoft.AspNetCore.Components.EventCallback.Factory.Create<PdfExportingEventArgs>(
                    this, (PdfExportingEventArgs args) =>
                    {
                        if (downloads.Count != 0) return;
                        args.FileName = "draft";
                        args.Options.Title("DraftCopy");
                    });
                return ReportExportPreparation.PrepareAsync(exporter, "Invoice", "Invoice.pdf", 1, null,
                    default, callback, default);
            }
        };
        var descriptor = Assert.Single(session.Exporters);
        await session.ExportAsync(descriptor, refresh: false);
        await session.ExportAsync(descriptor, refresh: false);
        Assert.Null(session.ExportError);
        Assert.Equal(2, downloads.Count);
        Assert.Equal("draft.pdf", downloads[0].Name);
        Assert.Contains("DraftCopy", downloads[0].Content);
        Assert.Equal("Invoice.pdf", downloads[1].Name);
        Assert.DoesNotContain("DraftCopy", downloads[1].Content);
    }

    private static Task<PreparedReport?> ShowAsync(PreviewSession session, string name) =>
        session.GenerateAsync(async token =>
        {
            var report = ReportBuilder.Create(name).Detail(b => b.Height(10)).Build();
            var document = await new ReportPaginator().PrepareAsync(new PaginationRequest
            {
                Definition = report.Definition,
                DataSources = report.DataSources
            }, cancellationToken: token);
            return (document, 1);
        });

    [Fact]
    public async Task RequestPrintAsync_CancelledPreparation_DoesNotOfferOldPreview()
    {
        await ShowAsync(_preview, "Old");
        await _output.RequestPrintAsync(refresh: true);
        Assert.Equal(1, _preparations);
        Assert.Null(_output.PendingPrint);
        Assert.False(_output.IsBusy);
        Assert.Empty(_printer.Jobs);
    }

    [Fact]
    public async Task ConfirmPrintAsync_OldDialogCannotPrintOrCloseAnotherJob()
    {
        await ShowAsync(_preview, "Orders");
        await _output.RequestPrintAsync(refresh: false);
        var old = Assert.IsType<PrintJob>(_output.PendingPrint);
        _output.Reset();
        await ShowAsync(_preview, "Returns");
        await _output.RequestPrintAsync(refresh: false);
        var current = Assert.IsType<PrintJob>(_output.PendingPrint);

        await _output.ConfirmPrintAsync(old, PrintRequest.Default);
        _output.ClosePrint(old);
        Assert.Same(current, _output.PendingPrint);
        Assert.Empty(_printer.Jobs);
        var request = new PrintRequest(Copies: 3);
        await _output.ConfirmPrintAsync(current, request);
        Assert.Equal(("Returns", request), Assert.Single(_printer.Jobs));
        Assert.False(_output.IsBusy);
    }

    [Fact]
    public async Task ConfirmPrintAsync_DuplicateWhileRunning_BlocksCompetingPreparationAndExport()
    {
        await ShowAsync(_preview, "Orders");
        await _output.RequestPrintAsync(refresh: false);
        var job = Assert.IsType<PrintJob>(_output.PendingPrint);
        _printer.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var printing = _output.ConfirmPrintAsync(job, PrintRequest.Default);
        try
        {
            await _output.ConfirmPrintAsync(job, PrintRequest.Default).WaitAsync(TimeSpan.FromSeconds(5));
            await _output.ExportAsync(_output.Exporters.Single(), refresh: true);
            await _output.RequestPrintAsync(refresh: true);
            Assert.Equal(0, _preparations);
            Assert.Single(_printer.Jobs);
        }
        finally
        {
            _printer.Gate.SetResult();
            await printing;
        }
        Assert.False(_output.IsBusy);
    }

    [Fact]
    public async Task ConfirmPrintAsync_PrinterFails_PreservesDialogForExplicitRetry()
    {
        await ShowAsync(_preview, "Orders");
        await _output.RequestPrintAsync(refresh: false);
        var job = Assert.IsType<PrintJob>(_output.PendingPrint);
        _printer.Failure = new InvalidOperationException("Offline");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _output.ConfirmPrintAsync(job, PrintRequest.Default));
        Assert.Same(job, _output.PendingPrint);
        Assert.Single(_printer.Jobs);
        _printer.Failure = null;
        await _output.ConfirmPrintAsync(job, PrintRequest.Default);
        Assert.Null(_output.PendingPrint);
        Assert.Equal(2, _printer.Jobs.Count);
    }

    [Fact]
    public async Task Dispose_ExportInProgress_CancelsReaderAndSkipsDownload()
    {
        await ShowAsync(_preview, "Orders");
        var export = _output.ExportAsync(_output.Exporters.Single(), refresh: false);
        await _exporter.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _output.Dispose();
        await export.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, _downloads);
        Assert.Null(_output.ExportError);
        Assert.False(_output.IsBusy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportAsync_DownloadFails_OnlyReportsFailureForOriginalPreview(bool switchTab)
    {
        await ShowAsync(_preview, "Orders");
        _downloadError = new InvalidOperationException("Download failed");
        var export = _output.ExportAsync(_output.Exporters.Single(), refresh: false);
        await _exporter.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (switchTab)
        {
            _output.Reset();
            await ShowAsync(_preview, "Returns");
        }
        _exporter.Release.SetResult();
        await export;
        Assert.Equal(switchTab ? null : "Download failed", _output.ExportError);
        Assert.False(_output.IsBusy);
    }

    [Fact]
    public async Task RequestPrintAsync_OtherDesignerBusy_UsesIndependentDocument()
    {
        await ShowAsync(_preview, "Orders");
        await _output.RequestPrintAsync(refresh: false);
        using var otherPreview = new PreviewSession(new DesignerState());
        await ShowAsync(otherPreview, "Returns");
        using var other = new DesignerOutputSession(otherPreview, null, () => throw new InvalidOperationException(),
            () => _printer, (_, _, _, _) => Task.CompletedTask, NullLogger.Instance);
        await other.RequestPrintAsync(refresh: false);
        await other.ConfirmPrintAsync(Assert.IsType<PrintJob>(other.PendingPrint), PrintRequest.Default);
        Assert.Equal("Returns", Assert.Single(_printer.Jobs).Name);
        Assert.Equal("Orders", _output.PendingPrint?.Document.Name);
        Assert.Empty(other.Exporters);
    }

    [Fact]
    public async Task Dispose_PrintInProgress_CancelsHostWithoutRetrying()
    {
        await ShowAsync(_preview, "Orders");
        await _output.RequestPrintAsync(refresh: false);
        var job = Assert.IsType<PrintJob>(_output.PendingPrint);
        _printer.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var printing = _output.ConfirmPrintAsync(job, PrintRequest.Default);
        _output.Dispose();
        await printing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Single(_printer.Jobs);
        Assert.Null(_output.PendingPrint);
        Assert.False(_output.IsBusy);
    }

    [Fact]
    public async Task ConfirmPrintAsync_ReopenedSamePreview_RejectsPreviousConfirmation()
    {
        await ShowAsync(_preview, "Orders");
        await _output.RequestPrintAsync(refresh: false);
        var old = Assert.IsType<PrintJob>(_output.PendingPrint);
        _output.ClosePrint(old);
        await _output.RequestPrintAsync(refresh: false);
        var current = Assert.IsType<PrintJob>(_output.PendingPrint);
        await _output.ConfirmPrintAsync(old, PrintRequest.Default);
        Assert.Empty(_printer.Jobs);
        Assert.Same(current, _output.PendingPrint);
    }

    public void Dispose()
    {
        _output.Dispose();
        _preview.Dispose();
    }
}
