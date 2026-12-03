using System.Diagnostics;
using System.Security.Cryptography;

namespace Reporting.Benchmarks;

/// <summary>A forward-only asynchronous destination that consumes bytes without retaining the document.</summary>
internal sealed class MeasuredHashStream : Stream
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    public long FirstWrite { get; private set; }
    public long BytesWritten { get; private set; }
    public string GetDigest() => Convert.ToHexString(_hash.GetHashAndReset());

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BytesWritten == 0) FirstWrite = Stopwatch.GetTimestamp();
        _hash.AppendData(buffer.Span);
        BytesWritten += buffer.Length;
        return ValueTask.CompletedTask;
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _hash.Dispose();
        base.Dispose(disposing);
    }
}
