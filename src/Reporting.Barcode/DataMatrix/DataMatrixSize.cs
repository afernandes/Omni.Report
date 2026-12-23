namespace Reporting.Barcode;

/// <summary>Classic ECC200 dimensions excluding the quiet zone, with capacity in data codewords.</summary>
public sealed record DataMatrixSize(int Columns, int Rows, int Capacity)
{
    /// <summary>All supported symbols in automatic selection order.</summary>
    public static IReadOnlyList<DataMatrixSize> All { get; } = Array.AsReadOnly(
        DataMatrixSymbol.Catalog.Select(s => new DataMatrixSize(s.Columns, s.Rows, s.Capacity)).ToArray());

    public DataMatrixShape Shape => Columns == Rows ? DataMatrixShape.Square : DataMatrixShape.Rectangle;
}
