using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
// Disambiguate primitives that collide with Reporting.Geometry / Reporting.Styling.
using GdiBitmap = System.Drawing.Bitmap;
using GdiBrush = System.Drawing.SolidBrush;
using GdiFont = System.Drawing.Font;
using GdiGraphics = System.Drawing.Graphics;
using GdiPen = System.Drawing.Pen;
using GdiSize = System.Drawing.SizeF;
using ReportingFont = Reporting.Styling.Font;
using ReportingPoint = Reporting.Geometry.Point;
using ReportingRectangle = Reporting.Geometry.Rectangle;
using ReportingSize = Reporting.Geometry.Size;

namespace Reporting.Rendering.Gdi;

/// <summary>
/// <see cref="IRenderingContext"/> backed by a GDI+ <see cref="GdiGraphics"/> surface. Used
/// by the Windows spooler (one <see cref="GdiGraphics"/> per page comes from
/// <see cref="System.Drawing.Printing.PrintPageEventArgs"/>), but also runs against any
/// <see cref="GdiGraphics"/> source — <c>Graphics.FromImage(bitmap)</c> in tests, for example.
/// </summary>
/// <remarks>
/// Coordinates flow as mils → pixels at the device's DPI; the page's <see cref="GdiGraphics"/>
/// is left at <see cref="GraphicsUnit.Pixel"/> and we convert explicitly. Text is drawn via
/// <c>Graphics.DrawString</c> so it stays as text in the printer/XPS spool (vector,
/// not bitmap).
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class GdiRenderingContext : IClippingRenderingContext, ITextMeasurer
{
    private readonly float _dpi;
    private readonly List<GdiBitmap> _pages = [];
    private readonly Stack<GraphicsState> _clipStack = new();
    private GdiGraphics? _graphics;
    private bool _ownsGraphics;
    private PhysicalPageSetup? _currentPage;
    private ContinuousPageBounds? _bounds;
    private readonly ContinuousPageOptions _continuousOptions = new();
    private Metafile? _recording;
    private MemoryStream? _recordingStream;

    /// <summary>Creates a context bound to an externally-owned <see cref="GdiGraphics"/>.
    /// Used by the print spooler — the caller (PrintDocument) owns the lifecycle.</summary>
    public GdiRenderingContext(GdiGraphics graphics, float? dpi = null)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        _graphics = graphics;
        _ownsGraphics = false;
        _dpi = dpi ?? graphics.DpiX;
        ConfigureGraphics(_graphics);
    }

    /// <summary>Creates a standalone context that owns a <see cref="GdiBitmap"/> per
    /// <see cref="BeginPage"/> call. Useful for headless rendering and unit tests.</summary>
    public GdiRenderingContext(float dpi = 96) : this(dpi, new ContinuousPageOptions()) { }

    /// <summary>Creates a standalone bitmap context with explicit limits for continuous pages.</summary>
    public GdiRenderingContext(float dpi, ContinuousPageOptions continuousOptions)
    {
        ArgumentNullException.ThrowIfNull(continuousOptions);
        continuousOptions.Validate();
        if (!float.IsFinite(dpi) || dpi <= 0) throw new ArgumentOutOfRangeException(nameof(dpi));
        _continuousOptions = continuousOptions;
        _dpi = dpi;
    }

    public IReadOnlyList<GdiBitmap> Pages => _pages;

    /// <summary>Operation used to resolve page artwork on this device.</summary>
    public PageFormDestination FormDestination { get; init; } = PageFormDestination.Export;

    /// <summary>Paper override for graphical printing.</summary>
    public PaperMode PaperMode { get; init; }

    public void BeginPage(PhysicalPageSetup pageSetup)
    {
        ArgumentNullException.ThrowIfNull(pageSetup);
        if (_currentPage is not null) EndPage();
        _currentPage = pageSetup;
        if (_graphics is null && pageSetup.IsContinuous)
        {
            BeginContinuousPage(pageSetup);
            return;
        }
        if (_graphics is null)
        {
            int widthPx = (int)Math.Ceiling(pageSetup.PageWidth.Px(_dpi));
            int heightPx = (int)Math.Ceiling(pageSetup.PageHeight.Px(_dpi));
            var bitmap = new GdiBitmap(widthPx, heightPx);
            bitmap.SetResolution(_dpi, _dpi);
            _graphics = GdiGraphics.FromImage(bitmap);
            _graphics.Clear(System.Drawing.Color.White);
            _ownsGraphics = true;
            ConfigureGraphics(_graphics);
            _pages.Add(bitmap);
        }
        if (pageSetup.Form is { } form && form.Includes(FormDestination, PaperMode))
        {
            form.Validate(pageSetup);
            var box = form.GetBounds(pageSetup);
            var area = new System.Drawing.RectangleF(box.X.Px(_dpi), box.Y.Px(_dpi), box.Width.Px(_dpi), box.Height.Px(_dpi));
            GdiWatermarkRenderer.DrawImage(_graphics, new WatermarkImage(form.Data)
            {
                Mode = form.PreserveAspectRatio ? WatermarkImageMode.Zoom : WatermarkImageMode.Stretch,
                Opacity = 1
            }, area, _dpi);
        }
        GdiWatermarkRenderer.Draw(_graphics, pageSetup, PageHeight(pageSetup), _dpi, WatermarkLayer.Background);
    }

    private float PageHeight(PhysicalPageSetup page)
        => page.IsContinuous ? _graphics!.VisibleClipBounds.Height : page.PageHeight.Px(_dpi);

    private void BeginContinuousPage(PhysicalPageSetup setup)
    {
        _bounds = new ContinuousPageBounds(setup, _dpi, _continuousOptions);
        using var reference = new GdiBitmap(1, 1);
        reference.SetResolution(_dpi, _dpi);
        using var graphics = GdiGraphics.FromImage(reference);
        var hdc = graphics.GetHdc();
        try
        {
            _recordingStream = new MemoryStream();
            _recording = new Metafile(_recordingStream, hdc,
                new RectangleF(0, 0, setup.PageWidth.Px(_dpi), (float)_bounds.MaxHeight),
                MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
            _graphics = GdiGraphics.FromImage(_recording);
            _ownsGraphics = true;
            ConfigureGraphics(_graphics);
        }
        catch
        {
            if (_ownsGraphics) _graphics?.Dispose();
            _graphics = null;
            _ownsGraphics = false;
            ReleaseRecording();
            _currentPage = null;
            throw;
        }
        finally { graphics.ReleaseHdc(hdc); }
    }

    public void EndPage()
    {
        try
        {
            while (_clipStack.Count > 0) PopClip();
            if (_recording is null && _currentPage is { } page && _graphics is not null)
                GdiWatermarkRenderer.Draw(_graphics, page, PageHeight(page), _dpi, WatermarkLayer.Foreground);
            if (_ownsGraphics && _graphics is not null)
            {
                _graphics.Flush();
                _graphics.Dispose();
                _graphics = null;
                _ownsGraphics = false;
            }
            if (_recording is not null)
            {
                var size = _bounds!.RasterSize();
                var bitmap = new GdiBitmap(size.Width, size.Height);
                try
                {
                    bitmap.SetResolution(_dpi, _dpi);
                    using var graphics = GdiGraphics.FromImage(bitmap);
                    ConfigureGraphics(graphics);
                    graphics.Clear(System.Drawing.Color.White);
                    GdiWatermarkRenderer.Draw(graphics, _currentPage!, size.Height, _dpi, WatermarkLayer.Background);
                    // Source is the physical frame, not the metafile's automatically computed ink bounds.
                    var unit = GraphicsUnit.Pixel;
                    var frame = _recording.GetBounds(ref unit);
                    graphics.DrawImage(_recording,
                        new RectangleF(0, 0, _currentPage!.PageWidth.Px(_dpi), (float)_bounds.MaxHeight),
                        frame, unit);
                    GdiWatermarkRenderer.Draw(graphics, _currentPage, size.Height, _dpi, WatermarkLayer.Foreground);
                    _pages.Add(bitmap);
                }
                catch { bitmap.Dispose(); throw; }
            }
        }
        finally
        {
            if (_recording is not null && _ownsGraphics)
            {
                _graphics?.Dispose();
                _graphics = null;
                _ownsGraphics = false;
            }
            ReleaseRecording();
            _currentPage = null;
        }
    }

    private void ReleaseRecording()
    {
        _recording?.Dispose();
        _recording = null;
        _recordingStream?.Dispose();
        _recordingStream = null;
        _bounds = null;
    }

    private void Track(RectangleF rect, float stroke = 0)
    {
        if (_bounds is null) return;
        rect.Inflate(stroke / 2 + 1, stroke / 2 + 1);
        _bounds.Include(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    private void TrackPath(GraphicsPath path, GdiPen? pen = null)
    {
        if (_bounds is null || path.PointCount == 0) return;
        using var outline = (GraphicsPath)path.Clone();
        // GetBounds(pen) expands by the miter limit even when the curve has no such join.
        // Widen measures the actual stroke; flattening bounds curves to 0.1 device units.
        if (pen is not null) outline.Widen(pen, null, 0.1f);
        else outline.Flatten(null, 0.1f);
        Track(outline.GetBounds());
    }

    public void DrawText(string text, ReportingRectangle bounds, TextStyle style)
    {
        EnsureGraphics();
        _bounds?.CountOperation();
        ArgumentNullException.ThrowIfNull(style);
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (style.Angle == 0)
        {
            DrawLocalText(text, bounds, style, null);
            return;
        }

        var frame = new TextRotation(bounds, style.Angle);
        var clip = bounds.ToRectF(_dpi);
        var state = _graphics!.Save();
        try
        {
            _graphics.SetClip(clip, CombineMode.Intersect);
            using var transform = new Matrix();
            transform.Translate((float)(frame.Transform.Offset.X * _dpi / 1000d),
                (float)(frame.Transform.Offset.Y * _dpi / 1000d));
            transform.Rotate((float)style.Angle);
            _graphics.MultiplyTransform(transform);
            DrawLocalText(text, frame.LocalBounds, style, ink =>
            {
                var center = frame.Transform.Project((ink.Left + ink.Right) * 500d / _dpi,
                    (ink.Top + ink.Bottom) * 500d / _dpi);
                var extent = frame.Transform.Extent(ink.Width, ink.Height);
                var mapped = new RectangleF((float)(center.X * _dpi / 1000d - extent.Width / 2),
                    (float)(center.Y * _dpi / 1000d - extent.Height / 2), (float)extent.Width, (float)extent.Height);
                return RectangleF.Intersect(clip, mapped);
            });
        }
        finally { _graphics.Restore(state); }
    }

    private void DrawLocalText(string text, ReportingRectangle bounds, TextStyle style, Func<RectangleF, RectangleF>? map)
    {
        using var font = CreateFont(style.Font);
        using var brush = new GdiBrush(style.ForeColor.ToGdiColor());
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = style.HorizontalAlignment.ToStringAlignment(),
            LineAlignment = style.VerticalAlignment.ToStringAlignment(),
            // A measured single line can be a fraction of a pixel shorter than the GDI+ line height.
            // Clip its ink instead of suppressing the entire run with LineLimit.
            FormatFlags = style.WordWrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap,
            Trimming = StringTrimming.None,
        };
        if (_bounds is not null && style.ForeColor.A > 0)
        {
            format.SetMeasurableCharacterRanges([new CharacterRange(0, text.Length)]);
            // GDI+ bounds a transformed region in device space. Measure locally before projecting once.
            var state = _graphics!.Save();
            try
            {
                _graphics.ResetTransform();
                var regions = _graphics.MeasureCharacterRanges(text, font, bounds.ToRectF(_dpi), format);
                try
                {
                    foreach (var region in regions)
                    {
                        var ink = region.GetBounds(_graphics);
                        var mapped = map is null ? ink : map(ink);
                        if (!mapped.IsEmpty) Track(mapped);
                    }
                }
                finally { foreach (var region in regions) region.Dispose(); }
            }
            finally { _graphics.Restore(state); }
        }
        _graphics!.DrawString(text, font, brush, bounds.ToRectF(_dpi), format);
    }

    public void DrawLine(ReportingPoint from, ReportingPoint to, PenStyle pen)
    {
        EnsureGraphics();
        _bounds?.CountOperation();
        ArgumentNullException.ThrowIfNull(pen);
        if (!pen.IsVisible)
        {
            return;
        }
        using var gdiPen = CreatePen(pen);
        if (pen.Color.A > 0)
        {
            Track(RectangleF.FromLTRB(Math.Min(from.X.Px(_dpi), to.X.Px(_dpi)), Math.Min(from.Y.Px(_dpi), to.Y.Px(_dpi)),
                Math.Max(from.X.Px(_dpi), to.X.Px(_dpi)), Math.Max(from.Y.Px(_dpi), to.Y.Px(_dpi))), gdiPen.Width);
        }

        _graphics!.DrawLine(gdiPen, from.ToPointF(_dpi), to.ToPointF(_dpi));
    }

    public void DrawRectangle(ReportingRectangle bounds, PenStyle? pen, BrushStyle? fill)
    {
        EnsureGraphics();
        _bounds?.CountOperation();
        var rect = bounds.ToRectF(_dpi);
        if (fill is not null && fill.IsVisible)
        {
            using var brush = CreateFillBrush(fill, rect);
            Track(rect);
            _graphics!.FillRectangle(brush, rect);
        }
        if (pen is not null && pen.IsVisible)
        {
            using var gdiPen = CreatePen(pen);
            if (pen.Color.A > 0) Track(rect, gdiPen.Width);
            _graphics!.DrawRectangle(gdiPen, rect.X, rect.Y, rect.Width, rect.Height);
        }
    }

    public void DrawEllipse(ReportingRectangle bounds, PenStyle? pen, BrushStyle? fill)
    {
        EnsureGraphics();
        _bounds?.CountOperation();
        var rect = bounds.ToRectF(_dpi);
        if (fill is not null && fill.IsVisible)
        {
            using var brush = CreateFillBrush(fill, rect);
            Track(rect);
            _graphics!.FillEllipse(brush, rect);
        }
        if (pen is not null && pen.IsVisible)
        {
            using var gdiPen = CreatePen(pen);
            if (pen.Color.A > 0) Track(rect, gdiPen.Width);
            _graphics!.DrawEllipse(gdiPen, rect);
        }
    }

    /// <summary>Builds the fill brush for a primitive: a solid colour, or a two-colour gradient when the brush
    /// carries one. Mirrors <c>SkiaPrimitiveRenderer.CreateFillPaint</c> point-for-point so the spooler prints
    /// what the PDF/PNG/SVG exporters render — before this, GDI silently flattened every gradient to its start
    /// colour. <see cref="BackgroundGradientType.Center"/> is a radial blend (start colour at the centre); the
    /// rest are linear along the same axes Skia uses.</summary>
    private static Brush CreateFillBrush(BrushStyle fill, RectangleF rect)
    {
        // No gradient, or a degenerate rect with no axis to blend along (GDI+ throws on a zero-length axis).
        if (!fill.HasGradient || fill.GradientEndColor is not { } end || rect.Width <= 0 || rect.Height <= 0)
        {
            return new GdiBrush(fill.Color.ToGdiColor());
        }

        if (fill.Gradient == BackgroundGradientType.Center)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(rect);
            return new PathGradientBrush(path)
            {
                CenterColor = fill.Color.ToGdiColor(),   // Skia puts colors[0] at the centre
                SurroundColors = [end.ToGdiColor()],
            };
        }

        var axis = GradientAxis.Create(fill, rect.Left, rect.Top, rect.Width, rect.Height);
        var (colors, positions) = GradientAxis.Stops(fill.Gradient, fill.Color.ToGdiColor(), end.ToGdiColor());
        return new LinearGradientBrush(new PointF(axis.X1, axis.Y1), new PointF(axis.X2, axis.Y2), colors[0], colors[^1])
        {
            WrapMode = WrapMode.TileFlipXY,
            InterpolationColors = new ColorBlend { Colors = colors, Positions = positions }
        };
    }

    public void DrawImage(ReadOnlySpan<byte> imageData, ReportingRectangle bounds,
        Reporting.Elements.ImageSizing sizing = Reporting.Elements.ImageSizing.Fit)
        => DrawImage(imageData, bounds, sizing, 0);

    /// <inheritdoc />
    public void DrawImage(ReadOnlySpan<byte> imageData, ReportingRectangle bounds,
        Reporting.Elements.ImageSizing sizing, double angle)
    {
        EnsureGraphics();
        _bounds?.CountOperation();
        if (imageData.IsEmpty)
        {
            return;
        }
        var copy = imageData.ToArray();
        using var ms = new MemoryStream(copy);
        using var image = Image.FromStream(ms);
        var p = Reporting.Elements.ImageSizingMath.Compute(sizing, bounds, image.Width, image.Height, angle);
        var dest = p.Dest.ToRectF(_dpi);
        var src = new System.Drawing.RectangleF(
            (float)(p.SrcX * image.Width), (float)(p.SrcY * image.Height),
            (float)(p.SrcW * image.Width), (float)(p.SrcH * image.Height));
        var ink = dest;
        if (p.Clip) ink.Intersect(bounds.ToRectF(_dpi));
        Track(ink);
        // Mirror edge texels so bicubic interpolation never samples transparent pixels outside the image.
        using var attributes = new ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        PointF[] vertices = [new(dest.Left, dest.Top), new(dest.Right, dest.Top),
            new(dest.Right, dest.Bottom), new(dest.Left, dest.Bottom)];
        int first = (int)angle / 90;
        PointF[] corners = [vertices[first], vertices[(first + 1) % 4], vertices[(first + 3) % 4]];
        var graphics = _graphics!;
        var saved = graphics.Save();
        try
        {
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (p.Clip)
            {
                graphics.SetClip(bounds.ToRectF(_dpi), CombineMode.Intersect);
            }
            graphics.DrawImage(image, corners, src, GraphicsUnit.Pixel, attributes);
        }
        finally
        {
            graphics.Restore(saved);
        }
    }

    public void DrawPath(Action<IPathBuilder> build, PenStyle? pen, BrushStyle? fill)
    {
        EnsureGraphics();
        _bounds?.CountOperation();
        ArgumentNullException.ThrowIfNull(build);
        var builder = new GdiPathBuilder(_dpi);
        using var path = builder.Path;
        build(builder);
        if (fill is not null && fill.IsVisible)
        {
            // The path's own bounding box anchors the gradient axis (Skia does the same for shape fills).
            using var brush = CreateFillBrush(fill, path.GetBounds());
            TrackPath(path);
            _graphics!.FillPath(brush, path);
        }
        if (pen is not null && pen.IsVisible)
        {
            using var gdiPen = CreatePen(pen);
            if (pen.Color.A > 0) TrackPath(path, gdiPen);
            _graphics!.DrawPath(gdiPen, path);
        }
    }

    public void PushClip(ReportingRectangle bounds, Unit cornerRadius)
    {
        EnsureGraphics();
        _bounds?.PushClip(bounds);
        _clipStack.Push(_graphics!.Save());
        var rect = bounds.ToRectF(_dpi);
        if (cornerRadius > Unit.Zero)
        {
            float r = Math.Min((float)cornerRadius.ToPixels(_dpi), Math.Min(rect.Width, rect.Height) / 2f);
            using var path = RoundedRectPath(rect, r);
            _graphics.SetClip(path, CombineMode.Intersect);
        }
        else
        {
            _graphics.SetClip(rect, CombineMode.Intersect);
        }
    }

    private static GraphicsPath RoundedRectPath(System.Drawing.RectangleF r, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void PopClip()
    {
        if (_graphics is not null && _clipStack.Count > 0)
        {
            _graphics.Restore(_clipStack.Pop());
            _bounds?.PopClip();
        }
    }

    public ReportingSize MeasureText(string text, TextStyle style, Unit? maxWidth = null)
        => Measure(text, style, maxWidth);

    public ReportingSize Measure(string text, TextStyle style, Unit? maxWidth = null)
    {
        ArgumentNullException.ThrowIfNull(style);
        var graphics = _graphics;
        GdiBitmap? scratch = null;
        if (graphics is null)
        {
            scratch = new GdiBitmap(1, 1);
            scratch.SetResolution(_dpi, _dpi);
            graphics = GdiGraphics.FromImage(scratch);
        }
        try
        {
            using var font = CreateFont(style.Font);
            var layoutArea = maxWidth is null
                ? new GdiSize(float.PositiveInfinity, float.PositiveInfinity)
                : new GdiSize(maxWidth.Value.Px(_dpi), float.PositiveInfinity);
            var measured = graphics.MeasureString(
                text ?? string.Empty,
                font,
                layoutArea,
                StringFormat.GenericTypographic);
            return style.PhysicalSize(new ReportingSize(
                Unit.FromPixels(measured.Width, _dpi),
                Unit.FromPixels(measured.Height, _dpi)));
        }
        finally
        {
            if (scratch is not null)
            {
                graphics.Dispose();
                scratch.Dispose();
            }
        }
    }

    public void Dispose()
    {
        if (_ownsGraphics)
        {
            _graphics?.Dispose();
        }
        _graphics = null;
        _ownsGraphics = false;
        _clipStack.Clear();
        ReleaseRecording();
        _currentPage = null;
        foreach (var bmp in _pages)
        {
            bmp.Dispose();
        }
        _pages.Clear();
    }

    /// <summary>Encodes the bitmap-backed page at the given index as PNG.</summary>
    public byte[] GetPagePng(int pageIndex)
    {
        using var ms = new MemoryStream();
        _pages[pageIndex].Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    private void EnsureGraphics()
    {
        if (_graphics is null)
        {
            throw new InvalidOperationException(
                "No active page or graphics surface. Call BeginPage first, or supply a Graphics in the constructor.");
        }
    }

    private GdiFont CreateFont(ReportingFont font)
        // A metafile graphics surface reports the reference device DPI, which can differ from
        // the requested bitmap DPI. Explicit pixel sizes keep recorded glyphs at the right scale.
        => GdiReportFonts.Create(font, _recording is null ? null : _dpi);

    private GdiPen CreatePen(PenStyle pen)
    {
        var width = pen.Thickness.Px(_dpi);
        var gdiPen = new GdiPen(pen.Color.ToGdiColor(), width)
        {
            DashStyle = pen.Style.ToDashStyle(),
        };
        return gdiPen;
    }

    private static void ConfigureGraphics(GdiGraphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PageUnit = GraphicsUnit.Pixel;
    }
}
