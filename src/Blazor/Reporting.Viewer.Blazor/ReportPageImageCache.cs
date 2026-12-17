using System.Collections;
using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

/// <summary>Rasterizes requested pages only, retaining at most three encoded images.
/// Each raster context is released before the requested image is returned.</summary>
public class ReportPageImageCache : IReadOnlyList<byte[]>
{
    private readonly ViewerPageCache _pages;

    /// <summary>Creates a PNG cache for an in-memory report.</summary>
    public ReportPageImageCache(RenderedReport report, float baseDpi = 96)
        => _pages = new ViewerPageCache(report, baseDpi, ReportViewerPageFormat.Png);

    /// <summary>Creates a PNG cache for a borrowed prepared report.</summary>
    public ReportPageImageCache(IPreparedPageSource report, float baseDpi = 96)
        => _pages = new ViewerPageCache(report, baseDpi, ReportViewerPageFormat.Png);

    /// <summary>Number of pages available without rasterization.</summary>
    public int Count => _pages.Count;

    /// <summary>Number of images retained in the cache.</summary>
    public int CachedPageCount => _pages.CachedPageCount;

    /// <summary>Raster density relative to the base DPI.</summary>
    public double Scale => _pages.Scale;

    /// <summary>Updates raster density and invalidates cached images when the density changes.</summary>
    public bool SetScale(double scale) => _pages.SetScale(scale);

    /// <summary>Gets the PNG for a zero-based page index.</summary>
    public byte[] this[int index] => _pages.GetImage(index).Png!;

    /// <summary>Enumerates PNGs on demand. Consumers retaining results own those references.</summary>
    public IEnumerator<byte[]> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
