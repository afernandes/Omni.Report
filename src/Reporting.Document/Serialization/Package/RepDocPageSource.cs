using System.IO.Compression;
using Reporting.Common;
using Reporting.Layout.Internal;

namespace Reporting.Layout;

/// <summary>Indexed physical pages. Open validates metadata. Pages are verified on first and subsequent reads.</summary>
public sealed class RepDocPageSource : IPreparedPageSource, IReportSectionSource, IDisposable
{
    private readonly ZipArchive _archive;
    private readonly PackageReader _reader;
    private readonly RepDocLimits _limits;
    private readonly Lock _gate = new();
    private int _leases;
    private bool _disposed;

    private RepDocPageSource(ZipArchive archive, int count, RepDocLimits limits, CancellationToken token)
    {
        _archive = archive;
        _limits = limits;
        _reader = new PackageReader(archive, count, limits, token);
    }

    internal static RepDocPageSource Open(Stream input, bool ownsInput, RepDocLimits limits, CancellationToken token)
    {
        ZipArchive? archive = null;
        try
        {
            limits.Validate();
            token.ThrowIfCancellationRequested();
            int count = PackageDirectory.Inspect(input, limits);
            archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: !ownsInput);
            return new RepDocPageSource(archive, count, limits, token);
        }
        catch
        {
            archive?.Dispose();
            if (ownsInput && archive is null) input.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public DocumentGlobalization? Globalization => _reader.Manifest.Globalization;

    /// <summary>Validated REPDOC format version.</summary>
    public int Version => _reader.Manifest.Version;

    /// <summary>Whether the index contains a form for at least one output page.</summary>
    public bool HasPageForms => _reader.HasPageForms;
    /// <summary>Checks the page index for artwork.</summary>
    public bool HasPageForm(int index) => _reader.HasPageForm(index);

    /// <summary>Document name.</summary>
    public string Name => _reader.Manifest.Name;
    /// <inheritdoc />
    public EquatableArray<PaginationDiagnostic> Diagnostics => _reader.Manifest.Diagnostics;
    /// <summary>Navigation destinations in document order.</summary>
    public IReadOnlyList<ReportSection> Sections => _reader.Sections;
    /// <summary>Total uncompressed size declared by the checked ZIP directory.</summary>
    public long ExpandedBytes => _reader.ExpandedBytes;
    /// <inheritdoc />
    public int PageCount
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _reader.Manifest.PageCount;
            }
        }
    }

    /// <summary>Reads and validates a zero-based page without decoding its neighbors.</summary>
    public RenderedPage GetPage(int index, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _reader.GetPage(index, cancellationToken);
        }
    }

    /// <inheritdoc />
    public IRenderedPageReader OpenPages(IEnumerable<int>? indexes = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int count = PageCount;
        List<int>? selection = null;
        if (indexes is not null)
        {
            selection = [];
            foreach (int index in indexes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)index >= (uint)count || selection.Count >= _limits.MaxPages)
                {
                    throw new ArgumentOutOfRangeException(nameof(indexes));
                }
                selection.Add(index);
            }
        }
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var reader = new RepDocPageReader(this, selection, selection?.Count ?? count, cancellationToken, _limits.MaxPageCacheBytes);
            _leases++;
            return reader;
        }
    }

    /// <summary>Checks every page and its navigation map, or only the requested pages, without retaining page contents.</summary>
    public void Validate(IEnumerable<int>? indexes = null, CancellationToken cancellationToken = default)
    {
        using var pages = OpenPages(indexes, cancellationToken);
        var sections = indexes is null ? new ReportSectionIndex() : null;
        for (int i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            sections?.AddPage(page, i);
        }
        if (sections is not null && !sections.Sections.SequenceEqual(Sections))
        {
            throw new InvalidDataException("Navigation map differs from document content.");
        }
    }

    /// <summary>Checks a contiguous zero-based selection against the materialization budget without reading pages.</summary>
    public bool CanMaterialize(int start, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (start > PageCount - count) throw new ArgumentOutOfRangeException(nameof(count));
        long bytes = 0;
        var countedImages = new HashSet<string>(StringComparer.Ordinal);
        for (int i = start; i < start + count; i++)
        {
            bytes += _reader.PageBytes(i, countedImages);
            if (bytes > _limits.MaxMaterializedBytes) return false;
        }
        return true;
    }

    /// <summary>Loads all pages and verifies the navigation map within the materialization budget.</summary>
    public RenderedReport Materialize(CancellationToken cancellationToken = default)
    {
        if (ExpandedBytes + _reader.ExpansionCost > _limits.MaxMaterializedBytes)
        {
            throw new InvalidDataException("Document exceeds the materialization limit. Use OpenPages instead.");
        }
        using var pages = OpenPages(cancellationToken: cancellationToken);
        var report = new RenderedReport(Name, new(pages)) { Diagnostics = Diagnostics, Globalization = Globalization };
        if (!report.GetSections().SequenceEqual(Sections)) throw new InvalidDataException("Invalid navigation map.");
        return report;
    }

    internal RenderedPage ReadLeased(int index, CancellationToken token, PageContentCache? cache)
    {
        lock (_gate) return _reader.GetPage(index, token, cache);
    }

    internal void Release()
    {
        lock (_gate)
        {
            if (--_leases == 0 && _disposed) _archive.Dispose();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_leases == 0) _archive.Dispose();
        }
    }
}
