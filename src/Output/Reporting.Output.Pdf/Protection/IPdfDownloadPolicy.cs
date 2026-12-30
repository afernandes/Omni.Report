namespace Reporting.Output.Pdf;

/// <summary>Server-side gate for every PDF download, including requests without explicit protection.</summary>
public interface IPdfDownloadPolicy
{
    PdfProtectionPrompt? Prompt => null;

    PdfPermissions Defaults { get; }

    ValueTask<IReportExporter> PrepareAsync(IReportExporter exporter, string documentName,
        int pageCount, PageRange? selection, PdfPermissions? requested, CancellationToken cancellationToken,
        PdfPurpose purpose = PdfPurpose.Download, IProgress<PdfProtectionStage>? progress = null);
}
