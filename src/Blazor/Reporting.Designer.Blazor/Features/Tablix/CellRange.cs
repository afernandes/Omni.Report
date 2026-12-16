using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

/// <summary>Inclusive logical coordinates. Merged cells are never expanded into individual slots.</summary>
internal readonly record struct CellRange(int Top, int Left, int Bottom, int Right)
{
    public static CellRange Of(TablixCell cell) => new(cell.RowIndex, cell.ColumnIndex,
        cell.RowIndex + cell.RowSpan - 1, cell.ColumnIndex + cell.ColumnSpan - 1);

    public bool Intersects(CellRange other) =>
        Left <= other.Right && Right >= other.Left && Top <= other.Bottom && Bottom >= other.Top;

    public CellRange Union(CellRange other) => new(Math.Min(Top, other.Top), Math.Min(Left, other.Left),
        Math.Max(Bottom, other.Bottom), Math.Max(Right, other.Right));

    public CellRange Expand(IEnumerable<TablixCell> cells)
    {
        var range = this;
        CellRange previous;
        do
        {
            previous = range;
            foreach (var cell in cells)
            {
                var bounds = Of(cell);
                if (range.Intersects(bounds)) range = range.Union(bounds);
            }
        } while (previous != range);
        return range;
    }

    public static string Column(int index)
    {
        var result = "";
        while (index >= 0)
        {
            result = (char)('A' + index % 26) + result;
            index = index / 26 - 1;
        }
        return result;
    }

    public override string ToString() => $"{Column(Left)}{Top + 1}" +
        (Left == Right && Top == Bottom ? "" : $":{Column(Right)}{Bottom + 1}");
}
