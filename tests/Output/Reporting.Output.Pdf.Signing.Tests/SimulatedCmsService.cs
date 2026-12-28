using System.Security.Cryptography;

namespace Reporting.Output.Pdf.Signing.Tests;

internal sealed class SimulatedCmsService(IPdfCmsSigner signer) : IRemoteCmsService
{
    private readonly Dictionary<Guid, (byte[] ContentHash, byte[] Signature)> _completed = [];
    internal bool LoseResponse { get; init; }
    internal bool Deny { get; init; }
    internal bool Hang { get; init; }
    internal int Submissions { get; private set; }
    internal int Signatures { get; private set; }
    internal int Queries { get; private set; }

    public async Task<byte[]> SubmitAsync(Guid operationId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        Submissions++;
        if (Deny) throw new UnauthorizedAccessException();
        if (Hang) await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        var hash = SHA256.HashData(content.Span);
        if (_completed.TryGetValue(operationId, out var previous))
        {
            if (!previous.ContentHash.AsSpan().SequenceEqual(hash))
                throw new InvalidOperationException("Operation ID reused for different data.");
            return previous.Signature;
        }
        var signature = await signer.SignAsync(operationId, content, cancellationToken);
        Signatures++;
        _completed.Add(operationId, (hash, signature));
        if (LoseResponse) throw new TimeoutException();
        return signature;
    }

    public Task<byte[]?> FindAsync(Guid operationId, CancellationToken cancellationToken)
    {
        Queries++;
        return Task.FromResult(_completed.TryGetValue(operationId, out var item) ? item.Signature : null);
    }
}
