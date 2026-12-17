using Reporting.Fonts;
using Reporting.Geometry;
using Reporting.Styling;
using SkiaSharp;

namespace Reporting.Rendering.Skia;

/// <summary>Shares native fonts within a single drawing context. Never retains report text.</summary>
internal sealed class SkiaTextMetrics(float dpi) : ITextMeasurer, IDisposable
{
    private const int Capacity = 64;
    private readonly Dictionary<(Font Font, float Dpi), SKFont> _fonts = new();
    private readonly Lock _gate = new();
    private bool _disposed;

    public Size Measure(string text, TextStyle style, Unit? maxWidth = null)
    {
        ArgumentNullException.ThrowIfNull(style);
        lock (_gate)
        {
            var font = Find(style.Font, dpi);
            return font is null
                ? SkiaPrimitiveRenderer.MeasureText(text, style, maxWidth, dpi)
                : SkiaPrimitiveRenderer.MeasureText(text, style, maxWidth, dpi, font);
        }
    }

    public Unit MeasureAscent(TextStyle style)
    {
        lock (_gate)
        {
            var font = Find(style.Font, 72f);
            if (font is not null) return Unit.FromPoint(-font.Metrics.Ascent);
            using var temporary = SkiaPrimitiveRenderer.CreateFont(style.Font, 72f);
            return Unit.FromPoint(-temporary.Metrics.Ascent);
        }
    }

    private SKFont? Find(Font font, float resolution)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        // A scoped resolver can substitute or reject the same family on the next call.
        if (ReportFonts.Current is not null) return null;
        var key = (font, resolution);
        if (_fonts.TryGetValue(key, out var cached)) return cached;
        if (_fonts.Count == Capacity) return null;
        var created = SkiaPrimitiveRenderer.CreateFont(font, resolution);
        _fonts.Add(key, created);
        return created;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (var font in _fonts.Values) font.Dispose();
            _fonts.Clear();
        }
    }
}
