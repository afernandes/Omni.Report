using Reporting.Common;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class ElementViewModel
{
    public TablixElement? FlatRowTemplate =>
        Src<TablixElement>() is { HasCustomFlatRows: true } table && !TablixIsMatrix ? table : null;

    public bool AppendTemplateRow(bool header)
    {
        if (TablixIsMatrix)
        {
            return false;
        }
        var table = Src<TablixElement>() ?? new TablixElement();
        var template = new FlatTablixTemplate(table);
        if (template.HasInvalidRows || template.HasInvalidSpans)
        {
            return false;
        }
        var heights = table.RowHeights.ToList();
        if (heights.Count > 0)
        {
            heights.Insert(header ? table.HeaderRowCount : heights.Count, FlatTablixTemplate.DefaultHeightMm);
        }
        Mutate<TablixElement>(t => header ? t with
        {
            HeaderRowCount = t.HeaderRowCount + 1,
            RowHeights = new(heights),
            Cells = new(t.Cells.Select(c => c.RowIndex < t.HeaderRowCount ? c : c with { RowIndex = c.RowIndex + 1 })),
        } : t with { DetailRowCount = t.DetailRowCount + 1, RowHeights = new(heights) });
        return true;
    }

    public bool TrySetTemplateCell(int row, int column, string value, int rowSpan, int columnSpan)
    {
        if (FlatRowTemplate is not { } table)
        {
            return false;
        }
        var cells = table.Cells.ToList();
        int index = cells.FindIndex(c => c.RowIndex == row && c.ColumnIndex == column);
        var cell = index < 0 ? new TablixCell(row, column, null) : cells[index];
        ReportElement? content = cell.Content switch
        {
            LabelElement label => label with { Text = value },
            TextBoxElement textBox => textBox with { Expression = value },
            null when row < table.HeaderRowCount => new LabelElement { Text = value },
            null => new TextBoxElement { Expression = value },
            _ => null,
        };
        if (content is null)
        {
            return false;
        }
        var edited = cell with { Content = content, RowSpan = rowSpan, ColumnSpan = columnSpan };
        if (index < 0)
        {
            cells.Add(edited);
        }
        else
        {
            cells[index] = edited;
        }
        var updated = table with { Cells = new EquatableArray<TablixCell>(cells) };
        var template = new FlatTablixTemplate(updated);
        if (template.HasInvalidRows || template.HasInvalidSpans)
        {
            return false;
        }
        Mutate<TablixElement>(_ => updated);
        return true;
    }

    public void RemoveTemplateCell(int row, int column)
    {
        if (FlatRowTemplate is not null)
        {
            Mutate<TablixElement>(t => t with { Cells = new(t.Cells.Where(c => c.RowIndex != row || c.ColumnIndex != column)) });
        }
    }
}
