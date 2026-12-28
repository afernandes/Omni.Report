namespace Reporting.Output.Pdf.Signing;

/// <summary>Host transport. Persist the operation ID and content binding before submitting.
/// Repeated submissions with the same ID must resolve to the same operation.</summary>
public interface IRemoteCmsService
{
    Task<byte[]> SubmitAsync(Guid operationId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Returns a completed CMS or null if completion is not confirmed. Never starts a signing operation.</summary>
    Task<byte[]?> FindAsync(Guid operationId, CancellationToken cancellationToken);
}
