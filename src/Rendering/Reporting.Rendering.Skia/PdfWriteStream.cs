namespace Reporting.Rendering.Skia;

/// <summary>Skia reads Position to build the cross-reference table even for forward-only outputs.</summary>
internal sealed class PdfWriteStream : Stream
{
    private readonly Stream _destination;
    private long _position;

    private PdfWriteStream(Stream destination) => _destination = destination;

    public static Stream For(Stream destination)
    {
        if (!destination.CanWrite) throw new ArgumentException("A writable PDF destination is required.", nameof(destination));
        return destination.CanSeek ? destination : new PdfWriteStream(destination);
    }

    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException();
    }

    public override bool CanWrite => _destination.CanWrite;
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override long Length => _position;
    public override void Flush() => _destination.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
    {
        _destination.Write(buffer, offset, count);
        _position += count;
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _destination.Write(buffer);
        _position += buffer.Length;
    }
}
