using Reporting.Barcode;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;
using CoreBarcodeSymbology = Reporting.Elements.BarcodeSymbology;
using EncoderSymbology = Reporting.Barcode.BarcodeSymbology;

namespace Reporting.Layout.Internal;

/// <summary>
/// Vector renderer for <see cref="BarcodeElement"/>: takes the element bounds, runs the
/// encoder, and emits one <see cref="DrawRectanglePrimitive"/> per bar/module. The output
/// is pure vectors — PDFs scale lossless and even thermal printers receive
/// resolution-independent geometry.
/// </summary>
internal static class BarcodeRenderer
{
    /// <summary>Encodes <paramref name="value"/> and emits primitives that fill the element's
    /// declared rectangle. Sets <paramref name="emitted"/> to true when geometry was produced;
    /// false when the value is empty or the encoder rejected the input (the caller can then
    /// log/fallback without crashing the entire report).</summary>
    public static IEnumerable<LayoutPrimitive> Render(
        BarcodeElement element,
        Rectangle bounds,
        string value,
        Color foreColor,
        Reporting.Rendering.TextStyle? textStrip,
        out bool emitted)
    {
        var list = new List<LayoutPrimitive>(64);
        emitted = false;
        if (string.IsNullOrEmpty(value)) return list;

        bool square = element.Symbology == CoreBarcodeSymbology.QrCode;
        var layout = new BarcodeLayout(bounds, element.Angle, square, element.ShowText && textStrip is not null);
        BarcodeGeometry geometry;
        try
        {
            geometry = square
                ? QrEncoder.ToGeometry(QrEncoder.EncodeUtf8(value, MapEcc(element.QrEcc)), quietZoneModules: 4)
                : Barcode1DEncoder.Encode(Map(element.Symbology), value, barHeight: 50, quietZoneModules: 10);
        }
        catch (ArgumentException)
        {
            // Invalid data leaves the symbol empty. Layout errors must still propagate.
            return list;
        }

        var fill = new BrushStyle(foreColor);
        foreach (var rect in layout.Project(geometry.NormalizedBars()))
        {
            list.Add(new DrawRectanglePrimitive { Bounds = rect, SourceElementId = element.Id, Fill = fill, Pen = null });
        }
        if (layout.Caption is { } strip && textStrip is not null)
        {
            list.Add(new DrawTextPrimitive
            {
                Text = value + geometry.Checksum,
                Bounds = strip,
                Style = layout.CaptionStyle(textStrip),
                SourceElementId = element.Id
            });
        }
        emitted = list.Count > 0;
        return list;
    }

    private static EncoderSymbology Map(CoreBarcodeSymbology s) => s switch
    {
        CoreBarcodeSymbology.Code128 => EncoderSymbology.Code128,
        CoreBarcodeSymbology.Code39 => EncoderSymbology.Code39,
        CoreBarcodeSymbology.Codabar => EncoderSymbology.Codabar,
        CoreBarcodeSymbology.Itf => EncoderSymbology.Itf,
        CoreBarcodeSymbology.Ean13 => EncoderSymbology.Ean13,
        CoreBarcodeSymbology.Ean8 => EncoderSymbology.Ean8,
        CoreBarcodeSymbology.UpcA => EncoderSymbology.UpcA,
        CoreBarcodeSymbology.Isbn => EncoderSymbology.Isbn,
        CoreBarcodeSymbology.Issn => EncoderSymbology.Issn,
        // QR is handled separately — never reaches this map.
        _ => throw new ArgumentException($"1D path doesn't handle {s}; QR uses a separate encoder."),
    };

    private static QrErrorCorrection MapEcc(QrEccLevel e) => e switch
    {
        QrEccLevel.Low => QrErrorCorrection.Low,
        QrEccLevel.Medium => QrErrorCorrection.Medium,
        QrEccLevel.Quartile => QrErrorCorrection.Quartile,
        QrEccLevel.High => QrErrorCorrection.High,
        _ => QrErrorCorrection.Medium,
    };
}
