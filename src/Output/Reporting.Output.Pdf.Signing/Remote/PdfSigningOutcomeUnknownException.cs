namespace Reporting.Output.Pdf.Signing;

/// <summary>Reconcile the existing operation with the provider before requesting another signature.</summary>
public sealed class PdfSigningOutcomeUnknownException(Guid operationId)
    : Exception("Remote signature status is unknown. Reconcile the original operation before proceeding.")
{
    public Guid OperationId { get; } = operationId;
}
