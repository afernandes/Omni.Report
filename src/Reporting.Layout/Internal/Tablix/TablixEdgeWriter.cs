using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

/// <summary>Emits each physical edge once, retaining only the previous row across record boundaries.</summary>
internal sealed class TablixEdgeWriter(List<LayoutPrimitive> output, double[] columns, string id)
{
    private readonly int[] _above = Enumerable.Repeat(-1, columns.Length - 1).ToArray();
    private readonly List<LayoutPrimitive> _lines = [];
    private readonly Dictionary<int, Border> _explicit = [];

    public void Register(int index, Border? border)
    {
        if (border is not null) _explicit.Add(index, border);
    }

    public void Row(int[] current, double top, double bottom)
    {
        Horizontal(current, top);
        for (int c = 0; c <= current.Length; c++)
        {
            int left = c > 0 ? current[c - 1] : -1;
            int right = c < current.Length ? current[c] : -1;
            if (left >= 0 && left == right) continue;
            var side = TablixBorders.Resolve(_explicit.GetValueOrDefault(left)?.Right,
                _explicit.GetValueOrDefault(right)?.Left);
            Write(columns[c], top, columns[c], bottom, side);
            Set(left, side, 2);
            Set(right, side, 0);
        }
        current.CopyTo(_above, 0);
    }

    public void Finish(double bottom)
    {
        Horizontal(null, bottom);
        output.AddRange(_lines);
    }

    private void Horizontal(int[]? current, double y)
    {
        for (int c = 0; c < _above.Length; c++)
        {
            int upper = _above[c];
            int lower = current?[c] ?? -1;
            if (upper >= 0 && upper == lower) continue;
            var side = TablixBorders.Resolve(_explicit.GetValueOrDefault(upper)?.Bottom,
                _explicit.GetValueOrDefault(lower)?.Top);
            Write(columns[c], y, columns[c + 1], y, side);
            Set(upper, side, 3);
            Set(lower, side, 1);
        }
    }

    private void Write(double x1, double y1, double x2, double y2, BorderSide side)
    {
        if (PenStyle.FromBorderSide(side) is { } pen)
        {
            _lines.Add(TablixRenderer.Line(x1, y1, x2, y2, pen, id));
        }
    }

    // Spreadsheet cells have only one border per side. Use the strongest segment on merged sides.
    private void Set(int index, BorderSide side, int edge)
    {
        if (index < 0 || output[index] is not DrawTextPrimitive { TableCell: { } cell } text) return;
        var border = cell.Border;
        var existing = edge switch { 0 => border.Left, 1 => border.Top, 2 => border.Right, _ => border.Bottom };
        if (existing == side || existing.IsVisible && existing.Thickness >= side.Thickness) return;
        var updated = edge switch
        {
            0 => border with { Left = side },
            1 => border with { Top = side },
            2 => border with { Right = side },
            _ => border with { Bottom = side }
        };
        output[index] = text with { TableCell = cell with { Border = updated } };
    }
}
