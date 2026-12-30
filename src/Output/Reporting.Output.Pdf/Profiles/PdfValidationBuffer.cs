using System.Diagnostics.Metrics;

namespace Reporting.Output.Pdf;

/// <summary>Stages documents requiring verification, protection or signing. Never throw across the native write callback.</summary>
internal sealed class PdfValidationBuffer : Stream
{
    private static readonly Meter Meter = new("OmniReport");
    private static readonly Histogram<long> StagedBytes = Meter.CreateHistogram<long>("omnireport.pdf.staged.bytes", "By");
    private readonly Stream _file;
    private readonly long _limit;
    private bool _sealed;
    private Exception? _failure;

    internal PdfValidationBuffer(long limit)
    {
        _limit = limit;
        if (OperatingSystem.IsBrowser())
            throw new PlatformNotSupportedException("Mandatory PDF verification requires a server-side exporter.");

        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            Options = FileOptions.DeleteOnClose | FileOptions.SequentialScan
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        _file = new FileStream(Path.Combine(Path.GetTempPath(), $"omni-archive-{Guid.NewGuid():N}.tmp"), options);
    }

    public override bool CanRead => _sealed && _file.CanRead;
    public override bool CanWrite => !_sealed && _file.CanWrite;
    public override bool CanSeek => _sealed && _file.CanSeek;
    public override long Length => _file.Length;
    public override long Position
    {
        get => _file.Position;
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        _sealed ? _file.Read(buffer, offset, count) : throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) =>
        _sealed ? _file.Seek(offset, origin) : throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Flush()
    {
        try { _file.Flush(); }
        catch (IOException error) { _failure ??= error; }
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (_sealed) throw new NotSupportedException();
        if (_failure is not null) return;
        if (buffer.Length > _limit - _file.Position)
        {
            _failure = new InvalidDataException("PDF validation storage limit exceeded.");
            return;
        }
        try { _file.Write(buffer); }
        catch (IOException error) { _failure = error; }
    }

    internal void CheckLimit()
    {
        if (_failure is not null) throw new InvalidDataException("Unable to stage the PDF for verification.", _failure);
    }

    internal void Seal()
    {
        Flush();
        CheckLimit();
        StagedBytes.Record(_file.Length);
        _sealed = true;
        Position = 0;
    }

    internal void Deliver(Stream destination, IPdfArchiveValidator validator, CancellationToken token)
    {
        Seal();
        token.ThrowIfCancellationRequested();
        if (!validator.Validate(this, PdfProfile.PdfA2b, token))
            throw new InvalidDataException("PDF/A-2b verification failed.");
        Position = 0;
        var buffer = new byte[65536];
        int count;
        while ((count = Read(buffer, 0, buffer.Length)) != 0)
        {
            token.ThrowIfCancellationRequested();
            destination.Write(buffer, 0, count);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _file.Dispose();
        base.Dispose(disposing);
    }
}
