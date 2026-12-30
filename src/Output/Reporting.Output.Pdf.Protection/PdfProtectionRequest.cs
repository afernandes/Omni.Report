namespace Reporting.Output.Pdf.Protection;

/// <summary>The host resolves the authenticated user and tenant independently of the report name.</summary>
public sealed record PdfProtectionRequest(Guid OperationId, string DocumentName, int? PageCount,
    PageRange? Selection, PdfProfile Profile, bool IsSigned, bool ProtectionRequested, PdfPermissions Permissions,
    PdfPurpose Purpose = PdfPurpose.Download);
