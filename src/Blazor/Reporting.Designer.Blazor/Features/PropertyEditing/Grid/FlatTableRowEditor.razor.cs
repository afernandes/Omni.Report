using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Components;

public partial class FlatTableRowEditor
{
    [Parameter, EditorRequired] public ElementViewModel Element { get; set; } = default!;
    protected override ElementViewModel EditedElement => Element;
    private TablixElement? _source;
    private TablixCell? _anchor;
    private int _row, _column, _rowSpan = 1, _columnSpan = 1;
    private string _text = string.Empty;
    private string? _error;
    private string CellLabel => _anchor?.Content is TextBoxElement ||
        (_anchor?.Content is null && _row >= _source?.HeaderRowCount) ? "Expression" : "Text";

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(Element.FlatRowTemplate, _source))
        {
            LoadCell();
        }
    }

    private static int ColumnCount(TablixElement table) => Math.Max(table.ColumnWidths.Count,
        table.Cells.Select(c => c.ColumnIndex + c.ColumnSpan).DefaultIfEmpty(0).Max());

    private string RowName(TablixElement table, int row) => row < table.HeaderRowCount
        ? T("Header {0}", row + 1) : T("Detail {0}", row - table.HeaderRowCount + 1);

    private void LoadCell()
    {
        _error = null;
        _source = Element.FlatRowTemplate;
        if (_source is null)
        {
            return;
        }
        _row = Math.Clamp(_row, 0, Math.Max(0, _source.HeaderRowCount + _source.DetailRowCount - 1));
        _column = Math.Clamp(_column, 0, ColumnCount(_source));
        _anchor = _source.Cells.FirstOrDefault(c => c.RowIndex == _row && c.ColumnIndex == _column);
        _text = _anchor?.Content switch
        {
            LabelElement label => label.Text,
            TextBoxElement textBox => textBox.Expression,
            _ => string.Empty,
        };
        _rowSpan = _anchor?.RowSpan ?? 1;
        _columnSpan = _anchor?.ColumnSpan ?? 1;
    }

    private void SelectRow(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out int row))
        {
            _row = Math.Max(1, row) - 1;
        }
        LoadCell();
    }

    private void SelectColumn(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out int col))
        {
            _column = Math.Max(1, col) - 1;
        }
        LoadCell();
    }

    private void AppendRow(bool header)
    {
        if (!Element.AppendTemplateRow(header))
        {
            _error = T("Resolve invalid or overlapping cells before adding rows.");
            return;
        }
        if (Element.FlatRowTemplate is { } table)
        {
            _row = header ? table.HeaderRowCount - 1 : table.HeaderRowCount + table.DetailRowCount - 1;
        }
        LoadCell();
    }

    private void Apply()
    {
        if (!Element.TrySetTemplateCell(_row, _column, _text, _rowSpan, _columnSpan))
        {
            _error = T("Choose an unoccupied cell and positive spans within the same header or detail block.");
            return;
        }
        LoadCell();
    }

    private void Remove()
    {
        Element.RemoveTemplateCell(_row, _column);
        LoadCell();
    }
}
