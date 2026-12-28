using Reporting.Barcode;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout;

public static partial class BarcodeInspector
{
    /// <summary>Determines whether the resolved symbol has a printable single-line caption.</summary>
    public static bool HasCaption(BarcodeElement element, BarcodeEncodingResult result) =>
        element.ShowText && result.DigitalLinkUri is null &&
        (element.Gs1 is not null || result.Family == BarcodeFamily.Linear ||
         result.Family == BarcodeFamily.Stacked && element.InputMode == BarcodeInputMode.Text);

    internal static string CaptionText(string value) => value.ReplaceLineEndings(" ").Replace('\t', ' ');

    internal static Pdf417Options FitPdf417(Pdf417Options options, Rectangle bounds, double angle, bool caption)
    {
        var area = new BarcodeLayout(bounds, angle, false, caption).SymbolBounds;
        return options.Fit(area.Width.Mils, area.Height.Mils, (int)angle);
    }

    private static BarcodeEncodingResult EncodePdf417(BarcodeElement code, string value, Rectangle bounds)
    {
        if (string.IsNullOrEmpty(value)) return new("BAR001", "The barcode value is empty.");
        if (!Enum.IsDefined(code.InputMode)) return new("BAR002", "The input representation is invalid.");
        if (bounds.Width <= Unit.Zero || bounds.Height <= Unit.Zero)
            return new("BAR004", "The barcode does not fit at the document resolution.");
        bool binary = code.InputMode == BarcodeInputMode.Base64;
        var options = new Pdf417Options
        {
            Columns = code.Pdf417Columns == 0 ? null : code.Pdf417Columns,
            Rows = code.Pdf417Rows == 0 ? null : code.Pdf417Rows,
            RowHeight = code.Pdf417RowHeight,
            ErrorCorrection = (Pdf417ErrorCorrectionLevel)code.Pdf417ErrorCorrection,
            Compaction = (Pdf417Compaction)code.Pdf417Compaction,
            TextEncoding = (Pdf417TextEncoding)code.TextEncoding,
            QuietZoneModules = code.QuietZoneModules
        };
        if (code.Angle is not (0 or 90 or 180 or 270))
            return new("BAR002", "Invalid barcode rotation.");
        options = FitPdf417(options, bounds, code.Angle, code.ShowText && !binary);
        return BarcodeEncoderRegistry.TryEncode(new Pdf417BarcodeEncoder(options, binary), value);
    }
}
