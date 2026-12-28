using Reporting.Barcode;
using Reporting.Elements;

namespace Reporting.Layout;

/// <summary>Encodes an evaluated barcode using the same settings as the paginator.</summary>
public static partial class BarcodeInspector
{
    private static readonly Dictionary<QrEccLevel, BarcodeEncoderRegistry> Registries =
        Enum.GetValues<QrEccLevel>().ToDictionary(level => level,
            level => BarcodeEncoderRegistry.Default.With(new QrBarcodeEncoder(MapEcc(level))));

    /// <summary>Encodes a resolved value without interpreting it as an expression.</summary>
    public static BarcodeEncodingResult Encode(BarcodeElement element, string value, Reporting.Barcode.Gs1.Gs1DigitalLink? digitalLink = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        return EncodeAt(element, value, element.Bounds, digitalLink);
    }

    internal static BarcodeEncodingResult EncodeAt(BarcodeElement element, string value, Geometry.Rectangle bounds,
        Barcode.Gs1.Gs1DigitalLink? digitalLink = null)
    {
        if (element.Gs1 is not null)
        {
            var settings = element.Gs1;
            return EncodeGs1(element, Barcode.Gs1.Gs1Validator.Parse(value, Target(element.Symbology, settings.Format), Profile(settings.Profile)), digitalLink);
        }
        if (element.Symbology == Elements.BarcodeSymbology.Pdf417)
            return EncodePdf417(element, value, bounds);
        var registry = Registries.GetValueOrDefault(element.QrEcc, BarcodeEncoderRegistry.Default);
        return element.Symbology == Elements.BarcodeSymbology.DataMatrix
            ? BarcodeEncoderRegistry.TryEncode(new DataMatrixBarcodeEncoder(MatrixOptions(element)), value)
            : registry.Encode(element.Symbology.ToString(), value);
    }

    private static DataMatrixOptions MatrixOptions(BarcodeElement element) => new()
    {
        Shape = element.MatrixShape switch
        {
            BarcodeMatrixShape.Auto => DataMatrixShape.Auto,
            BarcodeMatrixShape.Rectangle => DataMatrixShape.Rectangle,
            BarcodeMatrixShape.Square => DataMatrixShape.Square,
            _ => (DataMatrixShape)(-1)
        },
        Columns = element.MatrixColumns == 0 ? null : element.MatrixColumns,
        Rows = element.MatrixRows == 0 ? null : element.MatrixRows,
        QuietZoneModules = element.QuietZoneModules,
        TextEncoding = element.TextEncoding switch
        {
            BarcodeTextEncoding.Utf8 => DataMatrixTextEncoding.Utf8,
            BarcodeTextEncoding.Latin1 => DataMatrixTextEncoding.Latin1,
            BarcodeTextEncoding.Ascii => DataMatrixTextEncoding.Ascii,
            _ => (DataMatrixTextEncoding)(-1)
        }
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
