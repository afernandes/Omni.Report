using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Viewer.Blazor;

internal sealed class ViewerPageCache
{
    private readonly IPagePreviewRenderer _renderer;
    private const long MaxRasterPixels = 16_000_000;
    private readonly Func<int, RenderedPage> _getPage;
    /// <summary>Creates a cache over an existing in-memory document.</summary>
    public ViewerPageCache(RenderedReport report, float baseDpi, ReportViewerPageFormat format,
        IPagePreviewRenderer? renderer = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        _renderer = renderer ?? BrowserReportOutput.Default;
        _baseDpi = ValidateDpi(baseDpi);
        _format = format;
        Count = report.PageCount;
        _getPage = index => report.Pages[index];
    }
    /// <summary>Creates a cache over borrowed prepared storage. The owner disposes the document.</summary>
    public ViewerPageCache(IPreparedPageSource report, float baseDpi, ReportViewerPageFormat format,
        IPagePreviewRenderer? renderer = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        _renderer = renderer ?? BrowserReportOutput.Default;
        _baseDpi = ValidateDpi(baseDpi);
        _format = format;
        Count = report.PageCount;
        _getPage = index =>
        {
            using var pages = report.OpenPages([index]);
            return pages[0];
        };
    }
    internal RenderedPage ReadPage(int index) => _getPage(index);

    private readonly float _baseDpi;
    private readonly ReportViewerPageFormat _format;
    private readonly string _svgIdPrefix = $"report-{Guid.NewGuid():N}-";

    private static float ValidateDpi(float dpi) => float.IsFinite(dpi) && dpi > 0
        ? dpi : throw new ArgumentOutOfRangeException(nameof(dpi));

    private readonly Dictionary<int, ViewerPageImage> _images = [];
    private readonly Queue<int> _order = [];
    private readonly object _gate = new();

    /// <summary>Number of pages available without rendering.</summary>
    public int Count { get; }

    /// <summary>Number of page previews currently retained.</summary>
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
        if (_format == ReportViewerPageFormat.Svg) return false;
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

    internal IEnumerable<(Reporting.Geometry.Rectangle Bounds, int Start, string Value)> FindFragments(ReportSearchMatch match)
    {
        ViewerPageImage? image;
        lock (_gate) _images.TryGetValue(match.PageIndex, out image);
        if (image is null || !image.FormattedBlocks.TryGetValue(match.PrimitiveIndex, out var text)) yield break;
        int end = match.Start + match.Length;
        foreach (var line in text.Lines)
        {
            if (line.Start >= end) break;
            if (line.Start + line.Length <= match.Start) continue;
            foreach (var part in line.Fragments)
            {
                int start = Math.Max(match.Start, part.Start);
                int stop = Math.Min(end, part.Start + part.Length);
                if (start < stop && text.VisibleBounds(part) is { } bounds)
                {
                    yield return (bounds, start - part.Start, text.Text[start..stop]);
                }
            }
        }
    }

    internal ViewerPageImage GetImage(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        lock (_gate)
        {
            if (_images.TryGetValue(index, out var image)) return image;
            var page = _getPage(index);
            int displayWidth = checked((int)Math.Ceiling(page.PageSetup.PageWidth.ToPixels(_baseDpi)));
            var blocks = new Dictionary<int, DrawTextPrimitive>();
            for (int i = 0; i < page.Primitives.Count; i++)
            {
                if (page.Primitives[i] is DrawTextPrimitive { Lines.Count: > 0 } text) blocks.Add(i, text);
            }
            var details = page.Primitives.OfType<DrawTextPrimitive>().SelectMany(InlineHitRegions.Create).ToArray();
            if (_format == ReportViewerPageFormat.Svg)
            {
                using var operation = Reporting.Diagnostics.ReportTelemetry.Start("render");
                var fragment = _renderer.RenderSvg(page);
                image = new ViewerPageImage(null, InlineSvg.ScopeIds(fragment.SvgMarkup, _svgIdPrefix),
                    displayWidth, fragment.AspectRatio, details, blocks);
                operation.Complete();
            }
            else
            {
                var surface = _renderer.RenderPng(page, FittingDpi(page, _baseDpi, Scale));
                image = new ViewerPageImage(surface.Png, null, displayWidth, surface.AspectRatio, details, blocks);
            }
            if (_images.Count == 3) _images.Remove(_order.Dequeue());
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
        long height = page.ResolvePageSetup().PageHeight.Mils;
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
}
