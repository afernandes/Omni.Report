namespace Reporting.Document.Tests;

internal sealed class TrackedPackageStream(byte[] bytes, bool seekable = true) : MemoryStream(bytes, writable: false)
{
    public override bool CanSeek => seekable;
    public long BytesRead { get; private set; }
    public long EarliestRead { get; private set; } = long.MaxValue;

    public override int Read(byte[] buffer, int offset, int count)
    {
        EarliestRead = Math.Min(EarliestRead, Position);
        int n = base.Read(buffer, offset, count);
        BytesRead += n;
        return n;
    }

    public override int Read(Span<byte> buffer)
    {
        EarliestRead = Math.Min(EarliestRead, Position);
        int n = base.Read(buffer);
        BytesRead += n;
        return n;
    }
}
