using Reporting.Common;

namespace Reporting.Elements;

/// <summary>Resolves non-overlapping cell anchors within the header and detail blocks of a flat table.</summary>
public sealed class FlatTablixTemplate
{
    /// <summary>Default physical height of each flat table row in millimeters.</summary>
    public const double DefaultHeightMm = 6.5;

    /// <summary>Resolve a minimum row height, including definitions without explicit heights.</summary>
    public static double HeightMm(TablixElement table, int index) =>
        index >= 0 && index < table.RowHeights.Count && IsHeight(table.RowHeights[index])
            ? table.RowHeights[index] : DefaultHeightMm;

    internal static bool IsHeight(double value) => value is >= 0.1 and <= 10000;

    /// <summary>Static rows in the normalized header.</summary>
    public int HeaderRows { get; }
    /// <summary>Rows per record in the normalized detail block.</summary>
    public int DetailRows { get; }
    /// <summary>Width of the grid in physical columns.</summary>
    public int Columns { get; }
    /// <summary>Valid cell anchors in row and column order.</summary>
    public IReadOnlyList<TablixCell> Cells { get; }
    /// <summary>Whether the definition contains invalid row counts or out-of-block row indices.</summary>
    public bool HasInvalidRows { get; }
    /// <summary>Whether the definition contains invalid or overlapping rectangles.</summary>
    public bool HasInvalidSpans { get; }

    /// <summary>Resolves the grid and identifies unsupported cells.</summary>
    public FlatTablixTemplate(TablixElement table)
    {
        HeaderRows = Math.Max(0, table.HeaderRowCount);
        DetailRows = Math.Max(1, table.DetailRowCount);
        HasInvalidRows = HeaderRows != table.HeaderRowCount || DetailRows != table.DetailRowCount;
        var accepted = new List<TablixCell>();
        var verticalSpans = new List<TablixCell>();
        int currentRow = -1;
        int lastColumnEnd = 0;
        Columns = table.ColumnWidths.Count;
        foreach (var cell in table.Cells.OrderBy(c => c.RowIndex).ThenBy(c => c.ColumnIndex))
        {
            long end = cell.RowIndex < HeaderRows ? HeaderRows : (long)HeaderRows + DetailRows;
            if (cell.RowIndex < 0 || cell.RowIndex >= end)
            {
                HasInvalidRows = true;
                continue;
            }
            if (currentRow != cell.RowIndex)
            {
                currentRow = cell.RowIndex;
                lastColumnEnd = 0;
                verticalSpans.RemoveAll(other => (long)other.RowIndex + other.RowSpan <= currentRow);
            }
            if (cell.ColumnIndex < lastColumnEnd || cell.ColumnSpan < 1 || cell.RowSpan < 1 ||
                (long)cell.ColumnIndex + cell.ColumnSpan >= int.MaxValue ||
                (long)cell.RowIndex + cell.RowSpan > end ||
                verticalSpans.Any(other => other.ColumnIndex < (long)cell.ColumnIndex + cell.ColumnSpan &&
                    cell.ColumnIndex < other.ColumnIndex + other.ColumnSpan))
            {
                HasInvalidSpans = true;
                continue;
            }
            accepted.Add(cell);
            lastColumnEnd = cell.ColumnIndex + cell.ColumnSpan;
            Columns = Math.Max(Columns, lastColumnEnd);
            if (cell.RowSpan > 1)
            {
                verticalSpans.Add(cell);
            }
        }
        Cells = accepted;
    }

    /// <summary>Counts rows before any headers are repeated for pagination.</summary>
    public int PhysicalRows(int records) => checked(HeaderRows + DetailRows * records);

    /// <summary>Resolves partial column weights for both the design surface and pagination.</summary>
    public static double[] ResolveWeights(EquatableArray<double> widths, int columns)
    {
        var weights = new double[columns];
        double sum = 0;
        for (int i = 0; i < Math.Min(columns, widths.Count); i++)
        {
            if (widths[i] > 0 && double.IsFinite(widths[i]))
            {
                weights[i] = widths[i];
                sum += widths[i];
            }
        }
        double fallback = sum > 0 ? sum / columns : 1;
        for (int i = 0; i < columns; i++)
        {
            if (weights[i] == 0)
            {
                weights[i] = fallback;
            }
        }
        return weights;
    }
}
