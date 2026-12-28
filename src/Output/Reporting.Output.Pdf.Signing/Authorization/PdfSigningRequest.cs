namespace Reporting.Output.Pdf.Signing;

/// <summary>Created per export. The host resolves tenant and user from its authenticated scope.</summary>
public sealed record PdfSigningRequest(Guid OperationId, string DocumentName, PdfProfile Profile,
    int? PageCount, PageRange? Selection);
