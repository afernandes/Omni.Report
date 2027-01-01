using Reporting.Layout;
using Reporting.Paper;
using Reporting.Printing;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class RecordingReportPrinter : IReportPrinter
{
    public PaperMode? LastPaper { get; private set; }
    public string Driver => "recording";
    public RenderedReport? Document { get; private set; }

    public Task<IReadOnlyList<PrinterInfo>> ListPrintersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PrinterInfo>>([new PrinterInfo("Recording printer", IsDefault: true)]);

    public Task<PrinterCapabilities> GetCapabilitiesAsync(string printerName, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PrinterCapabilities(printerName, new([PaperSize.A4]), [], false, true));

    public Task<PrintResult> PrintAsync(RenderedReport report, PrintOptions options, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastPaper = options.PaperMode;
        Document = report;
        return Task.FromResult(new PrintResult(true, report.PageCount));
    }
}
