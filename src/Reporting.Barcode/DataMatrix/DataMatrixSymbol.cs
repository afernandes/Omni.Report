// Adapted from ZXing SymbolInfo and DataMatrixSymbolInfo144.
// Copyright 2006 Jeremias Maerki. Apache-2.0. See LICENSE-ZXing.txt.
namespace Reporting.Barcode;

internal sealed record DataMatrixSymbol(int Columns, int Rows, int Capacity, int Blocks = 1)
{
    // Region counts follow the classic ECC200 grid. DMRE is a separate extension.
    public int Across => Columns != Rows ? (Columns > 26 ? 2 : 1) : Regions;
    public int Down => Columns != Rows ? 1 : Regions;
    private int Regions => Columns switch { <= 26 => 1, <= 52 => 2, <= 104 => 4, _ => 6 };
    public int DataWidth => Columns - 2 * Across;
    public int DataHeight => Rows - 2 * Down;
    public int TotalWords => DataWidth * DataHeight / 8;

    private static readonly DataMatrixSymbol[] Sizes =
    [
        new(10, 10, 3), new(12, 12, 5), new(18, 8, 5), new(14, 14, 8), new(32, 8, 10),
        new(16, 16, 12), new(26, 12, 16), new(18, 18, 18), new(20, 20, 22), new(36, 12, 22),
        new(22, 22, 30), new(36, 16, 32), new(24, 24, 36), new(26, 26, 44), new(48, 16, 49),
        new(32, 32, 62), new(36, 36, 86), new(40, 40, 114), new(44, 44, 144), new(48, 48, 174),
        new(52, 52, 204, 2), new(64, 64, 280, 2), new(72, 72, 368, 4), new(80, 80, 456, 4),
        new(88, 88, 576, 4), new(96, 96, 696, 4), new(104, 104, 816, 6), new(120, 120, 1050, 6),
        new(132, 132, 1304, 8), new(144, 144, 1558, 10)
    ];

    internal static IReadOnlyList<DataMatrixSymbol> Catalog => Sizes;

    public static DataMatrixSymbol Select(DataMatrixOptions options, int words)
    {
        bool validSize = false;
        foreach (var size in Sizes)
        {
            var shape = size.Columns == size.Rows ? DataMatrixShape.Square : DataMatrixShape.Rectangle;
            if (options.Shape != DataMatrixShape.Auto && shape != options.Shape) continue;
            if (options.Columns.HasValue && (options.Columns != size.Columns || options.Rows != size.Rows)) continue;
            validSize = true;
            if (size.Capacity >= words) return size;
        }
        if (!validSize) throw new ArgumentException("Unsupported ECC200 dimensions or shape.", nameof(options));
        throw new BarcodeCapacityException();
    }
}
