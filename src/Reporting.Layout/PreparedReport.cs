using System.IO.Compression;
using System.Text.Json;
using Reporting.Common;
using Reporting.Layout.Internal;

namespace Reporting.Layout;

/// <summary>A paginated document backed by private temporary storage. Only the index and a requested
/// page need remain in managed memory. Dispose to close and delete the owned temporary file.</summary>
public sealed class PreparedReport : IDisposable, IPreparedPageSource, IReportSectionSource
{
    private readonly FileStream _storage;
    private readonly long _maxBytes;
    private readonly List<(long Offset, int Length)> _pages = [];
    private readonly ReportSectionIndex _sections = new();
    private HashSet<int>? _formPages;

    /// <summary>Whether the prepared document contains artwork.</summary>
    public bool HasPageForms
    {
        get { lock (_gate) { ThrowIfDisposed(); return _formPages is not null; } }
    }

    /// <summary>Checks the page index for artwork.</summary>
    public bool HasPageForm(int index)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            return _formPages?.Contains(index) == true;
        }
    }

    private readonly object _gate = new();
    private bool _disposed;
    private int _readers;

    private readonly bool _compress;

    internal PreparedReport(string name, PreparedReportOptions options, bool compress = false)
    {
        _compress = compress;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxStorageBytes);
        Name = name;
        _maxBytes = options.MaxStorageBytes;
        var directory = options.TemporaryDirectory ?? Path.GetTempPath();
        Directory.CreateDirectory(directory);
        var streamOptions = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            BufferSize = 4096,
            Options = FileOptions.DeleteOnClose | FileOptions.RandomAccess
        };
        if (!OperatingSystem.IsWindows())
        {
            streamOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }
        _storage = new FileStream(Path.Combine(directory, $"omnireport-{Guid.NewGuid():N}.tmp"), streamOptions);
    }

    /// <summary>Copies a recorded drawing into viewer-owned storage without executing a report definition.</summary>
    public static PreparedReport FromRenderedReport(RenderedReport report, PreparedReportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        cancellationToken.ThrowIfCancellationRequested();
        var document = new PreparedReport(report.Name, options ?? new());
        try
        {
            foreach (var page in report.Pages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                document.Append(page);
            }
            document.Diagnostics = report.Diagnostics;
            document.Globalization = report.Globalization;
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    /// <summary>Report name.</summary>
    public string Name { get; }

    /// <summary>Validated culture identifiers of the prepared document.</summary>
    public DocumentGlobalization? Globalization { get; internal set; }

    /// <summary>Number of prepared pages.</summary>
    public int PageCount { get { lock (_gate) { return _disposed ? 0 : _pages.Count; } } }

    int IPreparedPageSource.PageCount
    {
        get
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                return _pages.Count;
            }
        }
    }

    IRenderedPageReader IPreparedPageSource.OpenPages(IEnumerable<int>? indexes, CancellationToken cancellationToken)
        => OpenPages(indexes, cancellationToken);

    /// <summary>Navigation entries collected during pagination. Access does not read page storage.</summary>
    public IReadOnlyList<ReportSection> Sections => _sections.Sections;

    /// <summary>Loads the complete document for consumers that require all pages, such as export and print.</summary>
    public RenderedReport ToRenderedReport()
    {
        using var pages = OpenPages();
        return new RenderedReport(Name, new(pages)) { Diagnostics = Diagnostics, Globalization = Globalization };
    }

    /// <summary>Opens a lazy selection of zero-based page indexes, or the whole document when omitted.
    /// An active reader keeps the backing file available if the owner closes the preview.</summary>
    public PreparedPageReader OpenPages(IEnumerable<int>? indexes = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = indexes?.ToArray();
        lock (_gate)
        {
            ThrowIfDisposed();
            if (selection is not null)
            {
                foreach (int index in selection)
                {
                    ArgumentOutOfRangeException.ThrowIfNegative(index);
                    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, PageCount);
                }
            }
            var reader = new PreparedPageReader(this, selection, cancellationToken);
            _readers++;
            return reader;
        }
    }

    /// <summary>Serialized bytes retained on disk.</summary>
    public long StorageBytes { get { lock (_gate) { ThrowIfDisposed(); return _storage.Length; } } }

    /// <summary>Definition limitations identified by the paginator.</summary>
    public EquatableArray<PaginationDiagnostic> Diagnostics { get; internal set; }

    internal void Append(RenderedPage page)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(page, PreparedPageCache.Options);
        if (_compress)
        {
            using var buffer = new MemoryStream();
            using (var compressor = new BrotliStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
            {
                compressor.Write(bytes);
            }
            bytes = buffer.ToArray();
        }
        lock (_gate)
        {
            ThrowIfDisposed();
            if (bytes.LongLength > _maxBytes - _storage.Length)
                throw new PaginationLimitExceededException(nameof(PreparedReportOptions.MaxStorageBytes), _maxBytes);
            long offset = _storage.Length;
            _storage.Position = offset;
            _storage.Write(bytes);
            _sections.AddPage(page, _pages.Count);
            if (page.HasPageForm) (_formPages ??= []).Add(_pages.Count);
            _pages.Add((offset, bytes.Length));
        }
    }

    /// <summary>Loads one zero-based page. The caller owns the returned immutable page reference.
    /// Cancellation is checked before reading and after deserialization.</summary>
    public RenderedPage GetPage(int index, CancellationToken cancellationToken = default)
        => ReadPage(index, cancellationToken, requireOpenOwner: true);

    internal RenderedPage ReadPage(int index, CancellationToken cancellationToken, bool requireOpenOwner = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (requireOpenOwner) ThrowIfDisposed();
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _pages.Count);
            var (offset, length) = _pages[index];
            _storage.Position = offset;
            var bytes = new byte[length];
            _storage.ReadExactly(bytes);
            using var input = _compress ? new BrotliStream(new MemoryStream(bytes), CompressionMode.Decompress) : null;
            var page = (input is null ? JsonSerializer.Deserialize<RenderedPage>(bytes, PreparedPageCache.Options)
                : JsonSerializer.Deserialize<RenderedPage>(input, PreparedPageCache.Options))
                ?? throw new InvalidDataException("The prepared page was empty.");
            cancellationToken.ThrowIfCancellationRequested();
            return page;
        }
    }

    /// <summary>Closes this document. Temporary storage is released when the last open reader closes.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _sections.Clear();
            CloseStorageIfUnused();
        }
    }

    internal void ReleaseReader()
    {
        lock (_gate)
        {
            _readers--;
            CloseStorageIfUnused();
        }
    }

    private void CloseStorageIfUnused()
    {
        if (_disposed && _readers == 0)
        {
            _storage.Dispose();
            _pages.Clear();
            _formPages = null;
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
