namespace Reporting.Output.Pdf.Signing.Tests;

internal sealed class TestCmsSigner(Func<byte[]> respond) : IPdfCmsSigner
{
    public int Calls { get; private set; }

    public ValueTask<byte[]> SignAsync(Guid operationId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        Calls++;
        return ValueTask.FromResult(respond());
    }
}
