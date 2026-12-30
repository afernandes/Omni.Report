using Microsoft.AspNetCore.Components;
using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor;

/// <summary>Resolves one download for the Viewer or Designer. No output has been written at this point.</summary>
public sealed record ReportExportPreparation(IReportExporter Exporter, string FileName)
{
    public static async Task<ReportExportPreparation?> PrepareAsync(IReportExporter exporter,
        string documentName, string fileName, int pageCount, PageRange? selection,
        EventCallback<ReportExportingEventArgs> exporting, EventCallback<PdfExportingEventArgs> pdfExporting,
        CancellationToken token, IPdfDownloadPolicy? policy = null,
        PdfProtectionDialog? dialog = null, bool protect = false)
    {
        token.ThrowIfCancellationRequested();
        ReportExportingEventArgs request = exporter.Format.Equals("pdf", StringComparison.OrdinalIgnoreCase)
            ? new PdfExportingEventArgs(documentName, fileName, pageCount, selection,
                (exporter as IProfiledPdfExporter)?.Profile ?? PdfProfile.Standard, exporter is ISignedPdfExporter, token)
            : new ReportExportingEventArgs(documentName, exporter.Format, fileName, pageCount, selection, token);

        if (exporting.HasDelegate) await exporting.InvokeAsync(request);
        token.ThrowIfCancellationRequested();
        if (request.Cancel) return null;
        if (request is PdfExportingEventArgs pdf)
        {
            var prompt = policy?.Prompt;
            if (protect && prompt is null) throw new UnauthorizedAccessException();
            if (protect || prompt?.Required == true)
                pdf.Options.Protection(_ => { });
            if (pdfExporting.HasDelegate) await pdfExporting.InvokeAsync(pdf);
            token.ThrowIfCancellationRequested();
            if (pdf.Cancel) return null;
            if (protect || prompt?.Required == true)
            {
                if (pdf.IsSigned || pdf.Options.EffectiveProfile(pdf.Profile) != PdfProfile.Standard)
                    throw new InvalidOperationException("Protection requires an unsigned standard PDF.");
                if (dialog is null || !await dialog.ConfirmAsync(pdf, policy!.Defaults, prompt!)) return null;
                token.ThrowIfCancellationRequested();
            }
            exporter = await pdf.Options.PrepareDownloadAsync(exporter, documentName, pageCount,
                selection, policy, token);
            if ((protect || prompt?.Required == true) && exporter is not IProtectedPdfExporter)
                throw new UnauthorizedAccessException("The server did not prepare protected output.");
        }

        return new(exporter, request.FileName == fileName ? fileName : Normalize(request.FileName, exporter.FileExtension));
    }

    private static string Normalize(string name, string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var safe = new string(name.Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray())
            .Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(safe)) throw new ArgumentException("A file name is required.", nameof(name));
        return safe.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? safe : safe + extension;
    }
}
