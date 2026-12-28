namespace Reporting.Output.Pdf.Signing;

/// <summary>Return null to deny. Never resolve an identity from report metadata.</summary>
public interface IPdfSigningAuthorizer
{
    ValueTask<PdfSigningGrant?> AuthorizeAsync(PdfSigningRequest request, CancellationToken cancellationToken);
}
