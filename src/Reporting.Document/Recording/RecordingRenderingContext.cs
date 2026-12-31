using Reporting.Common;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;

namespace Reporting.Layout;

/// <summary>
/// <see cref="IRenderingContext"/> that <em>buffers</em> draw calls into a
/// <see cref="RenderedReport"/> instead of rasterizing/vector-emitting anywhere.
/// </summary>
/// <remarks>
/// <para>Useful when you author a report with the low-level canvas API
/// (<see cref="IRenderingContext"/> / <see cref="ITextMeasurer"/> directly) but still want
/// to feed the resulting page into consumers that expect a <see cref="RenderedReport"/> —
/// the XLSX exporter, the PDF exporter (vector), the Windows spooler printer, the ESC/POS
/// printer, and the Blazor viewer all consume <c>RenderedReport</c>.</para>
///
/// <para>Bridges the two worlds without forcing the caller to build a
/// <c>ReportDefinition</c> just to get tabular Excel output for a hand-drawn invoice.</para>
///
/// <para><b>Measurement</b> is delegated to a real <see cref="ITextMeasurer"/> passed in
/// the constructor (typically a <c>SkiaRenderingContext</c>) — recording can't fabricate
/// font metrics, but it also doesn't need its own rendering backend.</para>
///
/// <para>Paths retain their original commands. Each primitive captures the active clip stack
/// in page coordinates, so it can be replayed independently.</para>
/// </remarks>
public sealed class RecordingRenderingContext : IClippingRenderingContext, ITextMeasurer, IComposedTextContext
{
    private readonly ITextMeasurer _measurer;
    private readonly List<RenderedPage> _pages = [];
    private readonly List<CanvasClip> _clips = [];
    private EquatableArray<CanvasClip>? _innerClips;
    private List<LayoutPrimitive>? _current;
    private PhysicalPageSetup? _currentSetup;
    private int _pageNumber;

    /// <summary>Creates the recorder.</summary>
    /// <param name="measurer">Supplies text metrics. Recording cannot invent them, but it also does not need
    /// its own rendering backend — typically a <c>SkiaRenderingContext</c>, or the arithmetic
    /// <c>AverageWidthTextMeasurer</c> when determinism matters more than exact glyph widths.</param>
    public RecordingRenderingContext(ITextMeasurer measurer)
    {
        ArgumentNullException.ThrowIfNull(measurer);
        _measurer = measurer;
    }

    /// <summary>Snapshots the recorded pages into a <see cref="RenderedReport"/>. Safe to call
    /// multiple times; closes the in-progress page if any.</summary>
    public RenderedReport ToRenderedReport(string name = "Canvas")
    {
        if (_current is not null)
        {
            EndPage();
        }
        return new RenderedReport(name, new EquatableArray<RenderedPage>([.. _pages]));
    }

    /// <summary>Captures the catalog context that was used to draw the pages.</summary>
    public RenderedReport ToLocalizedReport(Globalization.ReportMessages messages, string name = "Canvas") =>
        ToRenderedReport(name) with { Globalization = DocumentGlobalization.FromMessages(messages) };

    /// <summary>Resolves one decoration per recorded page using the original page number and final count.
    /// Returning null suppresses the decoration. The recording remains unchanged.</summary>
    public RenderedReport ToRenderedReport(string name, Func<int, int, PageWatermark?> resolveWatermark)
    {
        ArgumentNullException.ThrowIfNull(resolveWatermark);
        EndPage();
        var pages = _pages.ToArray();
        for (int i = 0; i < pages.Length; i++)
        {
            var page = pages[i];
            var mark = resolveWatermark(page.PageNumber, pages.Length);
            pages[i] = page with { PageSetup = PageColors.Freeze(page.PageSetup with { Watermark = mark }) };
        }
        return new RenderedReport(name, pages);
    }

    /// <summary>Pages closed so far. A page still being drawn is not in here until
    /// <see cref="EndPage"/> or <see cref="ToRenderedReport(string)"/> closes it.</summary>
    public IReadOnlyList<RenderedPage> Pages => _pages;

    /// <summary>Starts a page with the given setup, closing the previous one if it is still open.</summary>
    public void BeginPage(PhysicalPageSetup pageSetup)
    {
        ArgumentNullException.ThrowIfNull(pageSetup);
        if (_current is not null)
        {
            EndPage();
        }
        _currentSetup = pageSetup;
        _current = [];
        _pageNumber++;
    }

    /// <summary>Closes the current page and appends it to <see cref="Pages"/>. No-op when no page is open.</summary>
    public void EndPage()
    {
        if (_current is null || _currentSetup is null)
        {
            return;
        }
        _pages.Add(PageColors.Create(_pageNumber, _currentSetup, _current.ToArray()));
        _current = null;
        _currentSetup = null;
        _clips.Clear();
        _innerClips = null;
    }

    /// <summary>Records a text run.</summary>
    public void DrawText(string text, Rectangle bounds, TextStyle style)
    {
        EnsurePage();
        Record(new DrawTextPrimitive
        {
            Bounds = bounds,
            Text = text,
            Style = style,
        });
    }

    /// <inheritdoc />
    public Unit MeasureAscent(TextStyle style) => _measurer.MeasureAscent(style);

    /// <inheritdoc />
    public void DrawFormattedText(CanvasTextBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        EnsurePage();
        Record(new DrawTextPrimitive
        {
            Bounds = block.Bounds,
            Text = block.Content.Text,
            Lines = block.Content.Lines,
            Style = block.Style
        });
    }

    /// <summary>Records a line. Its bounds are the axis-aligned box enclosing the segment, so hit-testing
    /// behaves the same as for primitives the paginator emits.</summary>
    public void DrawLine(Point from, Point to, PenStyle pen)
    {
        EnsurePage();
        // Bounds is the axis-aligned box that encloses the segment — keeps hit-testing
        // consistent with paginator-emitted primitives.
        var x = from.X < to.X ? from.X : to.X;
        var y = from.Y < to.Y ? from.Y : to.Y;
        var w = (from.X > to.X ? from.X : to.X) - x;
        var h = (from.Y > to.Y ? from.Y : to.Y) - y;
        Record(new DrawLinePrimitive
        {
            Bounds = new Rectangle(x, y, w, h),
            From = from,
            To = to,
            Pen = pen,
        });
    }

    /// <summary>Records a rectangle.</summary>
    public void DrawRectangle(Rectangle bounds, PenStyle? pen, BrushStyle? fill)
    {
        EnsurePage();
        Record(new DrawRectanglePrimitive
        {
            Bounds = bounds,
            Pen = pen,
            Fill = fill,
        });
    }

    /// <summary>Records an ellipse.</summary>
    public void DrawEllipse(Rectangle bounds, PenStyle? pen, BrushStyle? fill)
    {
        EnsurePage();
        Record(new DrawEllipsePrimitive
        {
            Bounds = bounds,
            Pen = pen,
            Fill = fill,
        });
    }

    /// <summary>Records an image, copying the bytes so the primitive outlives the caller's buffer — a
    /// recorded page is meant to be handed to an exporter later, possibly on another thread.</summary>
    public void DrawImage(ReadOnlySpan<byte> imageData, Rectangle bounds,
        Reporting.Elements.ImageSizing sizing = Reporting.Elements.ImageSizing.Fit)
        => DrawImage(imageData, bounds, sizing, 0);

    /// <inheritdoc />
    public void DrawImage(ReadOnlySpan<byte> imageData, Rectangle bounds,
        Reporting.Elements.ImageSizing sizing, double angle)
    {
        EnsurePage();
        var copy = imageData.ToArray();
        Record(new DrawImagePrimitive
        {
            Bounds = bounds,
            Data = new EquatableArray<byte>(copy),
            Sizing = sizing,
            Angle = QuarterTurn.Validate(angle),
        });
    }

    /// <summary>Invokes the callback once and records the completed path as one drawing operation.</summary>
    public void DrawPath(Action<IPathBuilder> build, PenStyle? pen, BrushStyle? fill)
    {
        EnsurePage();
        ArgumentNullException.ThrowIfNull(build);
        var builder = new RecordingPathBuilder();
        build(builder);
        Record(builder.Snapshot(pen, fill));
    }

    /// <summary>Intersects the current clip with a rectangle until the matching pop or end of page.</summary>
    public void PushClip(Rectangle bounds, Unit cornerRadius)
    {
        EnsurePage();
        _clips.Add(new CanvasClip(bounds, cornerRadius));
        _innerClips = null;
    }

    /// <summary>Restores the enclosing clip. Popping the page's default clip has no effect.</summary>
    public void PopClip()
    {
        EnsurePage();
        if (_clips.Count == 0) return;
        _clips.RemoveAt(_clips.Count - 1);
        _innerClips = null;
    }

    private void Record(LayoutPrimitive primitive)
    {
        if (_clips.Count > 0)
        {
            primitive = primitive with
            {
                ClipBounds = _clips[0].Bounds,
                ClipCornerRadius = _clips[0].CornerRadius,
                AdditionalClips = _clips.Count == 1 ? default
                    : (_innerClips ??= new EquatableArray<CanvasClip>(_clips.Skip(1)))
            };
        }
        _current!.Add(primitive);
    }

    /// <summary>Delegates to the injected measurer.</summary>
    public Size MeasureText(string text, TextStyle style, Unit? maxWidth = null)
        => _measurer.Measure(text, style, maxWidth);

    /// <summary>Delegates to the injected measurer. Same as <see cref="MeasureText"/>; both exist because the
    /// recorder implements <c>IRenderingContext</c> and <c>ITextMeasurer</c> at once.</summary>
    public Size Measure(string text, TextStyle style, Unit? maxWidth = null)
        => _measurer.Measure(text, style, maxWidth);

    /// <summary>Closes any page still open, so a recording used in a <c>using</c> never loses its last page.</summary>
    public void Dispose()
    {
        if (_current is not null)
        {
            EndPage();
        }
    }

    private void EnsurePage()
    {
        if (_current is null)
        {
            throw new InvalidOperationException("No active page. Call BeginPage first.");
        }
    }
}
