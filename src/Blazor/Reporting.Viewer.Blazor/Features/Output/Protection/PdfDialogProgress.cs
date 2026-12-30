using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor;

/// <summary>Preserve synchronous host observers while dispatching UI updates to the renderer.</summary>
internal sealed class PdfDialogProgress(IProgress<PdfProtectionStage>? host, IProgress<PdfProtectionStage> dialog)
    : IProgress<PdfProtectionStage>
{
    public void Report(PdfProtectionStage value)
    {
        host?.Report(value);
        dialog.Report(value);
    }
}
