namespace Reporting.Barcode;

/// <summary>PDF417 settings. The optional aspect ratio is the usable width divided by height
/// after caption and rotation adjustments. Without a box, target a compact 3:1 symbol.</summary>
public sealed record Pdf417Options
{
    public int? Columns { get; init; }
    public int? Rows { get; init; }
    public int RowHeight { get; init; } = 3;
    public int QuietZoneModules { get; init; } = 2;
    public double? AspectRatio { get; init; }
    public Pdf417Compaction Compaction { get; init; }
    public Pdf417TextEncoding TextEncoding { get; init; }
    public Pdf417ErrorCorrectionLevel ErrorCorrection { get; init; } = Pdf417ErrorCorrectionLevel.Auto;

    public Pdf417Options Fit(double width, double height, int angle = 0)
    {
        if (angle is not (0 or 90 or 180 or 270)) throw new ArgumentOutOfRangeException(nameof(angle));
        if (!double.IsFinite(width) || width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height) || height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        return this with { AspectRatio = angle is 90 or 270 ? height / width : width / height };
    }

    internal void Validate()
    {
        if (Columns is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(Columns));
        if (Rows is < 3 or > 90) throw new ArgumentOutOfRangeException(nameof(Rows));
        if (Rows * Columns > 928) throw new ArgumentException("A PDF417 symbol cannot exceed 928 codewords.");
        if (RowHeight < 3) throw new ArgumentOutOfRangeException(nameof(RowHeight));
        if (QuietZoneModules < 2) throw new ArgumentOutOfRangeException(nameof(QuietZoneModules));
        if (AspectRatio is double ratio && (!double.IsFinite(ratio) || ratio <= 0))
            throw new ArgumentOutOfRangeException(nameof(AspectRatio));
        if (!Enum.IsDefined(Compaction)) throw new ArgumentOutOfRangeException(nameof(Compaction));
        if (!Enum.IsDefined(TextEncoding)) throw new ArgumentOutOfRangeException(nameof(TextEncoding));
        if (!Enum.IsDefined(ErrorCorrection)) throw new ArgumentOutOfRangeException(nameof(ErrorCorrection));
    }
}
