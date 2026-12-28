namespace Reporting.Barcode;

/// <summary>Logical dimensions and actual codeword budget of a full PDF417 symbol.</summary>
public sealed record Pdf417Dimensions(int Columns, int Rows, int RowHeight, int QuietZoneModules,
    Pdf417ErrorCorrectionLevel ErrorCorrection, int DataCodewords)
{
    public int CorrectionCodewords => 2 << (int)ErrorCorrection;
    public int Capacity => Columns * Rows - CorrectionCodewords - 1;
    public int PaddingCodewords => Capacity - DataCodewords;
    public double Width => 17 * Columns + 69 + 2d * QuietZoneModules;
    public double Height => (double)Rows * RowHeight + 2d * QuietZoneModules;

    internal static Pdf417Dimensions Select(int count, Pdf417Options options)
    {
        var level = options.ErrorCorrection == Pdf417ErrorCorrectionLevel.Auto
            ? RecommendedLevel(count) : options.ErrorCorrection;
        int required = count + 1 + (2 << (int)level);
        if (required > 928) throw new BarcodeCapacityException();

        int bestColumns = 0, bestRows = 0;
        double bestScale = -1;
        double ratio = options.AspectRatio ?? 3;
        for (int columns = options.Columns ?? 1; columns <= (options.Columns ?? 30); columns++)
        {
            // With a fixed width, extra rows can only reduce X or add padding.
            int rows = options.Rows ?? Math.Max(3, (required + columns - 1) / columns);
            if (rows > 90 || rows * columns < required || rows * columns > 928) continue;
            double width = columns * 17 + 69 + 2d * options.QuietZoneModules;
            double height = rows * (double)options.RowHeight + 2d * options.QuietZoneModules;
            double scale = Math.Min(ratio / width, 1 / height);
            if (scale < bestScale || (scale == bestScale && rows * columns >= bestRows * bestColumns)) continue;
            bestScale = scale;
            bestRows = rows;
            bestColumns = columns;
        }
        if (bestColumns == 0) throw new BarcodeCapacityException();
        return new(bestColumns, bestRows, options.RowHeight, options.QuietZoneModules, level, count);
    }

    // Thresholds from ZXing PDF417ErrorCorrection.java. Never silently lower the level.
    private static Pdf417ErrorCorrectionLevel RecommendedLevel(int count) => count switch
    {
        <= 40 => Pdf417ErrorCorrectionLevel.Level2,
        <= 160 => Pdf417ErrorCorrectionLevel.Level3,
        <= 320 => Pdf417ErrorCorrectionLevel.Level4,
        _ => Pdf417ErrorCorrectionLevel.Level5
    };
}
