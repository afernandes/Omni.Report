namespace Reporting.Elements;

/// <summary>A rectangular snapshot of complete anchors, independent of subsequent table edits.</summary>
public sealed class FlatTablixRange
{
    private readonly TablixCell[] _cells;

    private FlatTablixRange(TablixCell[] cells, int rows, int columns)
    {
        _cells = cells;
        Rows = rows;
        Columns = columns;
    }

    /// <summary>Physical row count including merged slots.</summary>
    public int Rows { get; }

    /// <summary>Physical column count including merged slots.</summary>
    public int Columns { get; }

    /// <summary>Capture a complete rectangle using zero-based template coordinates.</summary>
    public static FlatTablixRange Copy(TablixElement table, int row, int column, int rows, int columns)
    {
        var grid = new FlatTablixTemplate(table);
        if (rows <= 0 || columns <= 0 || !Fits(table, grid, row, column, rows, columns))
        {
            throw new ArgumentException("Select a complete rectangular range of a flat table.");
        }
        var cells = grid.Cells.Where(c => Inside(c, row, column, rows, columns))
            .Select(c => c with { RowIndex = c.RowIndex - row, ColumnIndex = c.ColumnIndex - column })
            .ToArray();
        if (cells.Sum(c => (long)c.ColumnSpan * c.RowSpan) != (long)rows * columns ||
            cells.Any(c => c.Content is TablixElement or IElementContainer { Children.Count: > 0 }))
        {
            throw new ArgumentException("The range contains gaps or nested elements.");
        }
        return new FlatTablixRange(cells, rows, columns);
    }

    /// <summary>Check bounds, existing merges and the header/detail boundary before replacing any cells.</summary>
    public bool CanPaste(TablixElement table, int row, int column) =>
        Fits(table, new FlatTablixTemplate(table), row, column, Rows, Columns) &&
        !_cells.Any(c => row + c.RowIndex < table.HeaderRowCount &&
            row + c.RowIndex + c.RowSpan > table.HeaderRowCount);

    /// <summary>Replace destination anchors atomically, assigning a fresh identity to each copy.</summary>
    public TablixElement Paste(TablixElement table, int row, int column)
    {
        if (!CanPaste(table, row, column))
        {
            throw new ArgumentException("The range exceeds the table or crosses a merged cell or section boundary.");
        }
        var cells = table.Cells.Where(c => !Inside(c, row, column, Rows, Columns))
            .Concat(_cells.Select(c => c with
            {
                RowIndex = row + c.RowIndex,
                ColumnIndex = column + c.ColumnIndex,
                Content = c.Content is null ? null : c.Content with { Id = Guid.NewGuid().ToString("n"), Name = null }
            }))
            .OrderBy(c => c.RowIndex).ThenBy(c => c.ColumnIndex);
        return table with { Cells = new(cells) };
    }

    private static bool Inside(TablixCell cell, int row, int column, int rows, int columns) =>
        cell.RowIndex >= row && cell.ColumnIndex >= column &&
        cell.RowIndex + cell.RowSpan <= row + rows && cell.ColumnIndex + cell.ColumnSpan <= column + columns;

    private static bool Fits(TablixElement table, FlatTablixTemplate grid, int row, int column, int rows, int columns)
    {
        if (table.IsMatrix() || grid.HasInvalidRows || grid.HasInvalidSpans || row < 0 || column < 0 ||
            (long)row + rows > (long)grid.HeaderRows + grid.DetailRows ||
            (long)column + columns > grid.Columns || (long)row + rows > int.MaxValue)
        {
            return false;
        }
        return !grid.Cells.Any(c => c.RowIndex < row + rows && c.ColumnIndex < column + columns &&
            c.RowIndex + c.RowSpan > row && c.ColumnIndex + c.ColumnSpan > column &&
            !Inside(c, row, column, rows, columns));
    }
}
