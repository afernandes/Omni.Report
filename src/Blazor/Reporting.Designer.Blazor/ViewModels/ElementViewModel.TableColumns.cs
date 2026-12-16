using Reporting.Elements;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class ElementViewModel
{
    internal TablixElement Table => Src<TablixElement>() ?? new TablixElement();

    public IReadOnlyList<TablixColumnView> TablixColumns
    {
        get
        {
            if (Kind != DesignerElementKind.Tablix)
            {
                return [];
            }
            var table = Table;
            var grid = new FlatTablixTemplate(table);
            if (grid.Columns > MaxDesignerColumns)
            {
                return [];
            }
            var anchors = grid.Cells.ToDictionary(c => (c.RowIndex, c.ColumnIndex));
            var columns = new TablixColumnView[grid.Columns];
            for (int i = 0; i < columns.Length; i++)
            {
                var header = anchors.GetValueOrDefault((0, i))?.Content as LabelElement;
                var detail = anchors.GetValueOrDefault((grid.HeaderRows, i))?.Content as TextBoxElement;
                columns[i] = new(header?.Text ?? "", detail?.Expression ?? "",
                    i < table.ColumnWidths.Count ? table.ColumnWidths[i] : 0)
                {
                    CanEditHeader = header is not null,
                    CanEditExpression = detail is not null
                };
            }
            return columns;
        }
    }

    // Keep the legacy column inspector bounded even for sparse, externally authored definitions.
    internal const int MaxDesignerColumns = FlatTablixEditor.MaximumAxisLength;

    private void EditColumns(Func<TablixElement, int, TablixElement> update)
    {
        if (Kind != DesignerElementKind.Tablix || TablixIsMatrix)
        {
            return;
        }
        var table = Table;
        var grid = new FlatTablixTemplate(table);
        if (!grid.HasInvalidRows && !grid.HasInvalidSpans && grid.Columns <= MaxDesignerColumns &&
            (long)grid.HeaderRows + grid.DetailRows <= MaxDesignerColumns)
        {
            var result = update(table, grid.Columns);
            if (result != table)
            {
                Mutate<TablixElement>(_ => result);
            }
        }
    }

    public void AddTablixColumn() => EditColumns((table, count) =>
        count >= MaxDesignerColumns ? table : new FlatTablixEditor(table).InsertColumn(count));

    public void RemoveTablixColumn(int index) => EditColumns((table, count) =>
        count <= 1 || index < 0 || index >= count ? table : new FlatTablixEditor(table).RemoveColumn(index));

    public void SetTablixColumn(int index, string? header = null, string? expression = null, double? width = null)
    {
        EditColumns((table, count) =>
        {
            if (index < 0 || index >= count || width is double w && (!double.IsFinite(w) || w < 0))
            {
                return table;
            }
            if (table.HasCustomFlatRows && (header is not null || expression is not null)) return table;
            if (header is not null || expression is not null)
            {
                table = table with
                {
                    Cells = new(table.Cells.Select(c => c.ColumnIndex != index ? c : c switch
                    {
                        { RowIndex: 0, Content: LabelElement label } when header is not null =>
                            c with { Content = label with { Text = header } },
                        { RowIndex: 1, Content: TextBoxElement text } when expression is not null =>
                            c with { Content = text with { Expression = expression } },
                        _ => c,
                    })),
                };
            }
            if (width is not double weight)
            {
                return table;
            }
            var widths = table.ColumnWidths.ToList();
            while (widths.Count <= index)
            {
                widths.Add(0);
            }
            widths[index] = weight;
            return table with { ColumnWidths = widths.Any(v => v > 0) ? new(widths) : default };
        });
    }

    internal ElementViewModel? CellOwner { get; private set; }
    internal ReportElement? CellSource { get; private set; }
    private TablixCell? _anchor;

    internal ElementViewModel CreateCellTarget(TablixCell cell)
    {
        var item = FromElement(cell.Content!);
        item.CellOwner = this;
        item._anchor = cell;
        item.CellSource = cell.Content;
        item.Changed += item.CommitCell;
        return item;
    }

    private void CommitCell() => CellOwner?.ApplyCellChanges([this], null);

    internal void ApplyCellChanges(IReadOnlyList<ElementViewModel> targets, Action<ElementViewModel>? update)
    {
        var table = Table;
        var replacements = new Dictionary<TablixCell, TablixCell>(ReferenceEqualityComparer.Instance);
        foreach (var item in targets)
        {
            if (item.CellOwner != this || item._anchor is not { } cell) return;
            var draft = item;
            if (update is not null)
            {
                draft = FromElement(item.ToElement());
                update(draft);
            }
            var content = draft.ToElement() with { Bounds = cell.Content!.Bounds };
            if (content != cell.Content) replacements[cell] = cell with { Content = content };
        }
        if (replacements.Count == 0 || table.Cells.Count(replacements.ContainsKey) != replacements.Count)
        {
            return;
        }
        if (update is null)
        {
            var item = targets[0];
            item._anchor = replacements[item._anchor!];
            item.CellSource = item._anchor.Content;
        }
        Mutate<TablixElement>(t => t with
        {
            Cells = new(t.Cells.Select(c => replacements.GetValueOrDefault(c, c))),
        });
    }
}
