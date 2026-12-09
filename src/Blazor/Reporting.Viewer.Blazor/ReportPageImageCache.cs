using System.Collections;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Rendering.Skia;

namespace Reporting.Viewer.Blazor;

/// <summary>Rasterizes requested pages only, retaining at most three encoded images.
/// Each raster context is released before the requested image is returned.</summary>
public class ReportPageImageCache : IReadOnlyList<byte[]>
{
    private const long MaxRasterPixels = 16_000_000;
    private readonly Func<int, RenderedPage> _getPage;
    /// <summary>Creates a cache over an existing in-memory document.</summary>
    public ReportPageImageCache(RenderedReport report, float baseDpi = 96)
    {
        ArgumentNullException.ThrowIfNull(report);
        _baseDpi = ValidateDpi(baseDpi);
        Count = report.PageCount;
        _getPage = index => report.Pages[index];
    }
    /// <summary>Creates a cache over borrowed prepared storage. The owner disposes the document.</summary>
    public ReportPageImageCache(PreparedReport report, float baseDpi = 96)
    {
        ArgumentNullException.ThrowIfNull(report);
        _baseDpi = ValidateDpi(baseDpi);
        Count = report.PageCount;
        _getPage = index => report.GetPage(index);
    }
    private readonly float _baseDpi;

    private static float ValidateDpi(float dpi) => float.IsFinite(dpi) && dpi > 0
        ? dpi : throw new ArgumentOutOfRangeException(nameof(dpi));

    private readonly Dictionary<int, ViewerPageImage> _images = [];
    private readonly Queue<int> _order = [];
    private readonly object _gate = new();

    /// <summary>Number of pages available without rasterization.</summary>
    public int Count { get; }

    /// <summary>Number of encoded images currently retained.</summary>
    public int CachedPageCount { get { lock (_gate) return _images.Count; } }

    // A base-resolution raster shown on a 2x screen, or at 200% zoom, is upscaled by the browser and the text blurs. The page
    // is rasterized at base DPI × scale instead — the <img> keeps its CSS size, it only gets more pixels.
    private const double MaxScale = 4;
    private const double ScaleStep = 0.25;

    /// <summary>Raster density relative to the base DPI: device pixel ratio × zoom. Pages that would exceed the pixel budget at
    /// this scale are rendered at the largest scale that fits.</summary>
    public double Scale { get; private set; } = 1;

    /// <summary>Sets <see cref="Scale"/> (clamped to 1–4, in quarter steps so small zoom changes reuse the cache)
    /// and drops the cached images when it changes.</summary>
    /// <returns><see langword="true"/> when the scale changed and pages will be rasterized again.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is NaN.</exception>
    public bool SetScale(double scale)
    {
        if (double.IsNaN(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
        var snapped = Math.Clamp(Math.Ceiling(scale / ScaleStep) * ScaleStep, 1, MaxScale);
        lock (_gate)
        {
            if (snapped == Scale) return false;
            Scale = snapped;
            _images.Clear();
            _order.Clear();
            return true;
        }
    }

    /// <summary>Gets the PNG for a zero-based page index.</summary>
    public byte[] this[int index] => GetImage(index).Png;

    internal ViewerPageImage GetImage(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        lock (_gate)
        {
            if (_images.TryGetValue(index, out var image)) return image;
            if (_images.Count == 3) _images.Remove(_order.Dequeue());
            var page = _getPage(index);
            using var renderer = new SkiaRenderingContext(FittingDpi(page, _baseDpi, Scale));
            RenderedReportPlayer.PlayPage(page, renderer);
            var surface = renderer.Pages[0];
            image = new ViewerPageImage(surface.PngBytes, (int)Math.Ceiling(page.PageSetup.PageWidth.ToPixels(_baseDpi)),
                (double)surface.WidthPx / surface.HeightPx,
                page.Primitives.OfType<DrawTextPrimitive>().Where(p => p.Drillthrough is not null).ToArray());
            _images.Add(index, image);
            _order.Enqueue(index);
            return image;
        }
    }

    // The DPI for the requested scale, lowered until the raster stays within the pixel budget; a page that does not
    // fit at the lower of base DPI and 96 DPI fails. The check uses the bitmap's own arithmetic — float DPI, each side rounded up — because
    // the square-root estimate alone lands a few thousand pixels over on rectangular pages.
    private static float FittingDpi(RenderedPage page, float baseDpi, double scale)
    {
        long height = page.PageSetup.PageHeight.Mils;
        if (page.PageSetup.IsContinuous)
        {
            height = Math.Max(40, page.Primitives.Select(primitive =>
                (long)primitive.Bounds.Y.Mils + primitive.Bounds.Height.Mils).DefaultIfEmpty(0).Max()
                + page.PageSetup.Margins.Bottom.Mils);
        }
        double minimumDpi = Math.Min(96f, baseDpi);
        var widthPixels = Math.Ceiling(page.PageSetup.PageWidth.Mils * minimumDpi / 1000);
        var heightPixels = Math.Ceiling(height * minimumDpi / 1000);
        if (widthPixels <= 0 || heightPixels <= 0 || widthPixels * heightPixels > MaxRasterPixels)
            throw new InvalidOperationException($"The page exceeds the preview limit of {MaxRasterPixels} pixels.");
        double targetDpi = Math.Min(baseDpi * scale, minimumDpi * Math.Sqrt(MaxRasterPixels / (widthPixels * heightPixels)));
        while (true)
        {
            var dpi = (float)targetDpi;
            var pixels = Math.Ceiling(page.PageSetup.PageWidth.Mils * (double)dpi / 1000)
                * Math.Ceiling(height * (double)dpi / 1000);
            if (pixels <= MaxRasterPixels) return dpi;
            targetDpi = Math.Max(minimumDpi, targetDpi * 0.999);
        }
    }

    /// <summary>Enumerates PNGs on demand. Consumers retaining results own those references.</summary>
    public IEnumerator<byte[]> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
