namespace Reporting.Output.Pdf.Signing;

/// <summary>Returns the binary RFC 3161 response for a DER-encoded request. The host controls the endpoint.</summary>
public interface IPdfTimestampAuthority
{
    ValueTask<byte[]> RequestAsync(ReadOnlyMemory<byte> request, CancellationToken cancellationToken);
}
