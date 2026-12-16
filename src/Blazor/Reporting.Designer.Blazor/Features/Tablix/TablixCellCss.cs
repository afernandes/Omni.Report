using System.Globalization;
using System.Text;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Tablix;

internal sealed class TablixCellCss
{
    private readonly Dictionary<(int Axis, int Start), TablixCell[]> _neighbors = [];

    public TablixCellCss(IReadOnlyList<TablixCell> cells)
    {
        Index(0, c => c.ColumnIndex);
        Index(1, c => c.ColumnIndex + c.ColumnSpan);
        Index(2, c => c.RowIndex);
        Index(3, c => c.RowIndex + c.RowSpan);

        void Index(int axis, Func<TablixCell, int> position)
        {
            foreach (var group in cells.GroupBy(position))
            {
                _neighbors[(axis, group.Key)] = group.OrderBy(c => axis < 2 ? c.RowIndex : c.ColumnIndex).ToArray();
            }
        }
    }

    private TablixCell? Find(int axis, int position, int offset)
    {
        if (!_neighbors.TryGetValue((axis, position), out var cells)) return null;
        int low = 0;
        int high = cells.Length - 1;
        while (low <= high)
        {
            int mid = low + (high - low) / 2;
            var c = cells[mid];
            int start = axis < 2 ? c.RowIndex : c.ColumnIndex;
            int size = axis < 2 ? c.RowSpan : c.ColumnSpan;
            if (offset < start) high = mid - 1;
            else if (offset >= start + size) low = mid + 1;
            else return c;
        }
        return null;
    }

    public string For(TablixCell cell)
    {
        var style = cell.Content?.Style ?? Style.Default;
        var css = new StringBuilder();
        int row = cell.RowIndex;
        int col = cell.ColumnIndex;
        var above = Find(3, row, col);
        var left = Find(1, col, row);
        var right = Find(0, col + cell.ColumnSpan, row);
        var below = Find(2, row + cell.RowSpan, col);
        var border = style.Border;

        // The shorter neighbor paints each segment of a merged edge. For equal lengths
        // the upper or left anchor owns the line, just as in the physical renderer.
        bool paintLeft = left is null || left.RowSpan > cell.RowSpan;
        bool paintTop = above is null || above.ColumnSpan > cell.ColumnSpan;
        bool paintRight = right is null || right.RowSpan >= cell.RowSpan;
        bool paintBottom = below is null || below.ColumnSpan >= cell.ColumnSpan;
        Edge("left", paintLeft, left?.Content?.Style.Border?.Right, border?.Left);
        Edge("top", paintTop, above?.Content?.Style.Border?.Bottom, border?.Top);
        Edge("right", paintRight, border?.Right, right?.Content?.Style.Border?.Left);
        Edge("bottom", paintBottom, border?.Bottom, below?.Content?.Style.Border?.Top);

        if (style.BackgroundColor is { } fill) css.Append($"background:{Rgb(fill)};");
        if (style.ForeColor is { } color) css.Append($"color:{Rgb(color)};");
        if (style.Font is { } font)
        {
            if (font.Family.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_'))
                css.Append($"font-family:'{font.Family}';");
            css.Append(CultureInfo.InvariantCulture, $"font-size:{font.Size}pt;");
            css.Append(font.Style.HasFlag(FontStyle.Bold) ? "font-weight:700;" : "font-weight:400;");
            if (font.Style.HasFlag(FontStyle.Italic)) css.Append("font-style:italic;");
            if (font.Style.HasFlag(FontStyle.Underline) || font.Style.HasFlag(FontStyle.Strikeout))
            {
                css.Append("text-decoration:");
                if (font.Style.HasFlag(FontStyle.Underline)) css.Append(" underline");
                if (font.Style.HasFlag(FontStyle.Strikeout)) css.Append(" line-through");
                css.Append(';');
            }
        }
        if (style.Padding is { } padding)
        {
            css.Append(CultureInfo.InvariantCulture,
                $"padding:{padding.Top.ToMm()}mm {padding.Right.ToMm()}mm {padding.Bottom.ToMm()}mm {padding.Left.ToMm()}mm;");
        }
        css.Append($"text-align:{style.HorizontalAlignment.ToString().ToLowerInvariant()};");
        if (style != Style.Default)
        {
            css.Append(style.VerticalAlignment switch
            {
                VerticalAlignment.Top => "align-content:start;",
                VerticalAlignment.Bottom => "align-content:end;",
                _ => "align-content:center;"
            });
            if (style.WordWrap) css.Append("white-space:normal;overflow-wrap:anywhere;");
        }
        return css.ToString();

        void Edge(string name, bool paint, BorderSide? first, BorderSide? second)
        {
            var edge = TablixBorders.Resolve(first, second);
            if (!paint || !edge.IsVisible)
            {
                css.Append($"border-{name}:none;");
                return;
            }
            string pattern = edge.Style switch
            {
                BorderLineStyle.Dashed or BorderLineStyle.DashDot => "dashed",
                BorderLineStyle.Dotted => "dotted",
                BorderLineStyle.Double => "double",
                _ => "solid"
            };
            css.Append(CultureInfo.InvariantCulture, $"border-{name}:{edge.Thickness.ToPoints()}pt {pattern} {Rgb(edge.Color)};");
        }
    }

    private static string Rgb(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}";
}
