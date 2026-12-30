namespace Reporting.Output.Pdf.Protection;

public interface IPdfProtectionPolicy
{
    PdfProtectionPrompt? Prompt => null;

    /// <summary>Return null to deny the download. Resolve secrets only on the server.</summary>
    ValueTask<PdfProtectionDecision?> AuthorizeAsync(PdfProtectionRequest request, CancellationToken cancellationToken);
}
