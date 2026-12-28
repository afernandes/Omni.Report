using System.Diagnostics;

namespace Reporting.Benchmarks;

internal sealed class PdfMeasurementStream(string path, Stopwatch clock) : FileStream(path, FileMode.CreateNew, FileAccess.Write)
{
    public double FirstWriteMs { get; private set; }

    public override void Write(byte[] buffer, int offset, int count)
    {
        base.Write(buffer, offset, count);
        if (count > 0 && FirstWriteMs == 0) FirstWriteMs = clock.Elapsed.TotalMilliseconds;
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        base.Write(buffer);
        if (!buffer.IsEmpty && FirstWriteMs == 0) FirstWriteMs = clock.Elapsed.TotalMilliseconds;
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await base.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (!buffer.IsEmpty && FirstWriteMs == 0) FirstWriteMs = clock.Elapsed.TotalMilliseconds;
    }
}
