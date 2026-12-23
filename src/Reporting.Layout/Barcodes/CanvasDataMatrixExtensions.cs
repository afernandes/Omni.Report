using Reporting.Barcode;

namespace Reporting.Rendering.Fluent;

/// <summary>Convenience methods for hosts referencing the layout engine and the barcode encoder.</summary>
public static class CanvasDataMatrixExtensions
{
    /// <summary>Draws text as a proportional ECC200 matrix.</summary>
    public static void DataMatrix(this CanvasPage page, string value, Action<CanvasBarcodeBuilder> configure,
        DataMatrixOptions? options = null) => Draw(page, DataMatrixEncoder.Encode(value, options), configure);

    /// <summary>Draws raw bytes as a proportional ECC200 matrix.</summary>
    public static void DataMatrix(this CanvasPage page, ReadOnlySpan<byte> value, Action<CanvasBarcodeBuilder> configure,
        DataMatrixOptions? options = null) => Draw(page, DataMatrixEncoder.EncodeBytes(value, options), configure);

    private static void Draw(CanvasPage page, BarcodeGeometry symbol, Action<CanvasBarcodeBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(page);
        page.MatrixCode(symbol.NormalizedBars(), symbol.ViewBoxWidth, symbol.ViewBoxHeight, configure);
    }
}
