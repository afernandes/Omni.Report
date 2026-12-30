namespace Reporting.Output.Pdf.Protection.Tests;

internal sealed class FailingDeliveryStream : MemoryStream
{
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Write(buffer.Span[..1]);
        throw new IOException("Simulated transport failure.");
    }
}
