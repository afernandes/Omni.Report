using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

public partial class TablixSurface
{
    private int _revision;
    private double PixelsPerMm => Math.Max(4, 6 * Zoom);

    private string RowTrack(int row)
    {
        double height = FlatTablixTemplate.HeightMm(Grid.Owner.Table, row);
        return Expanded
            ? FormattableString.Invariant($"{Math.Max(24, height * PixelsPerMm)}px")
            : FormattableString.Invariant($"minmax(0,{height}fr)");
    }

    private void ResizeRow(int row, ChangeEventArgs e)
    {
        if (double.TryParse(e.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double mm))
        {
            Grid.ResizeRow(History, row, mm);
        }
        _revision++;
    }

    private void ResizeRowKey(KeyboardEventArgs e, int row, double height)
    {
        if (e.Key is "ArrowUp" or "ArrowDown")
        {
            Grid.ResizeRow(History, row, Math.Round(height + (e.Key == "ArrowUp" ? -0.5 : 0.5), 2));
        }
        else if (e.Key == "Home")
        {
            Grid.ResizeRow(History, row, FlatTablixTemplate.DefaultHeightMm);
        }
    }

    private string AxisTitle(bool row, (int First, int Last)? span)
    {
        if (span is not { } range) return T(row ? "Row" : "Column");
        string Address(int index) => row ? (index + 1).ToString(CultureInfo.InvariantCulture) : CellRange.Column(index);
        var label = Address(range.First);
        if (range.First != range.Last) label += "–" + Address(range.Last);
        return T(row ? "Row {0}" : "Column {0}", label);
    }

    private void ChangeAxis(bool row, ChangeEventArgs e)
    {
        _revision++;
        if (Grid.ChangeAxis(History, row, e.Value?.ToString() ?? ""))
        {
            _reveal = _restoreFocus = true;
        }
    }

    private void Resize(int left, ChangeEventArgs e)
    {
        if (double.TryParse(e.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var fraction))
        {
            Grid.Resize(History, left, fraction);
        }
    }

    private void ResizeKey(KeyboardEventArgs e, int left, double fraction)
    {
        if (e.Key is "ArrowLeft" or "ArrowRight")
        {
            Grid.Resize(History, left, fraction + (e.Key == "ArrowLeft" ? -0.02 : 0.02));
        }
    }
}
