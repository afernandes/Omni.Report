using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class PromptDownloadPolicy(bool required) : IPdfDownloadPolicy
{
    public PdfProtectionPrompt Prompt { get; } = new(required, !required);
    public PdfPermissions Defaults { get; } = new();
    public PdfPermissions? Requested { get; private set; }

    public ValueTask<IReportExporter> PrepareAsync(IReportExporter exporter, string documentName,
        int pageCount, PageRange? selection, PdfPermissions? requested, CancellationToken cancellationToken,
        PdfPurpose purpose = PdfPurpose.Download, IProgress<PdfProtectionStage>? progress = null)
    {
        Requested = requested;
        // Deliberately return ordinary output to verify the dialog fails closed.
        return ValueTask.FromResult(exporter);
    }
}
