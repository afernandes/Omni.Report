namespace Reporting.Output.Pdf.Signing;

/// <summary>Returns a detached CMS for the supplied byte ranges. Do not retain the borrowed content.</summary>
public interface IPdfCmsSigner
{
    ValueTask<byte[]> SignAsync(Guid operationId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);
}
