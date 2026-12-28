using Reporting.Barcode;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Draws full PDF417 symbols using the same physical layout as report bands.</summary>
public static class CanvasPdf417Extensions
{
    /// <summary>Encodes text in the configured box. Opt into a caption with Caption(value).</summary>
    public static void Pdf417(this CanvasPage page, string value, Action<CanvasBarcodeBuilder> configure,
        Pdf417Options? options = null)
    {
        var box = CanvasBarcodeBuilder.Resolve(configure);
        Draw(page, box.Bounds, box.Angle, box.Caption, box.Style, options, value, default, false);
    }

    /// <summary>Draws text with an optional human-readable caption at absolute coordinates.</summary>
    public static void Pdf417(this CanvasPage page, string value, Rectangle bounds, double angle = 0,
        bool showText = false, Pdf417Options? options = null, TextStyle? style = null) =>
        Draw(page, bounds, angle, showText ? value : null, style ?? TextStyle.Default, options, value, default, false);

    /// <summary>Encodes bytes directly, without a text caption.</summary>
    public static void Pdf417(this CanvasPage page, ReadOnlySpan<byte> value, Action<CanvasBarcodeBuilder> configure,
        Pdf417Options? options = null)
    {
        var box = CanvasBarcodeBuilder.Resolve(configure);
        Draw(page, box.Bounds, box.Angle, null, box.Style, options, null, value, false);
    }

    /// <summary>Decodes canonical Base64 before drawing binary PDF417, without a text caption.</summary>
    public static void Pdf417Base64(this CanvasPage page, string value, Action<CanvasBarcodeBuilder> configure,
        Pdf417Options? options = null)
    {
        var box = CanvasBarcodeBuilder.Resolve(configure);
        Draw(page, box.Bounds, box.Angle, null, box.Style, options, value, default, true);
    }

    private static void Draw(CanvasPage page, Rectangle bounds, double angle, string? caption,
        TextStyle style, Pdf417Options? options, string? value, ReadOnlySpan<byte> bytes, bool base64)
    {
        ArgumentNullException.ThrowIfNull(page);
        var fitted = BarcodeInspector.FitPdf417(options ?? new(), bounds, angle, !string.IsNullOrEmpty(caption));
        var symbol = value is null ? Pdf417Encoder.EncodeBytes(bytes, fitted) :
            base64 ? Pdf417Encoder.EncodeBase64(value, fitted) : Pdf417Encoder.Encode(value, fitted);
        var layout = BarcodeLayout.Proportional(bounds, angle, symbol.ViewBoxWidth, symbol.ViewBoxHeight,
            !string.IsNullOrEmpty(caption));
        var bars = layout.Project(symbol.NormalizedBars()).ToArray();
        if (bars.Any(bar => bar.Width <= Unit.Zero || bar.Height <= Unit.Zero))
            throw new InvalidDataException("BAR004: The barcode does not fit at the document resolution.");

        var fill = new BrushStyle(style.ForeColor);
        foreach (var bar in bars)
        {
            page.Context.DrawRectangle(bar, null, fill);
        }
        if (layout.Caption is { } strip && caption is not null)
        {
            string text = BarcodeInspector.CaptionText(caption);
            var captionStyle = layout.CaptionStyle(style);
            page.Text(text, strip, layout.FitCaption(captionStyle, page.MeasureText(text, captionStyle)));
        }
    }
}
