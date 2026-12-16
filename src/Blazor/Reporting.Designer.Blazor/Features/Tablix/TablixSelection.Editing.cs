using Reporting.Designer.Blazor.Features.Tablix.Data;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

internal sealed partial class TablixSelection
{
    public DesignerState? Designer { get; init; }
    public FlatTablixRange? Clipboard { get; set; }
    public Action<FlatTablixRange>? Copied { get; init; }
    public string? Message { get; private set; }
    public string? SourceName => owner.Bindings.IsBound(nameof(TablixElement.DataSetName)) ? null :
        !string.IsNullOrWhiteSpace(owner.Table.DataSetName) ? owner.Table.DataSetName :
        Designer?.Report.FindBand(DesignerBandKind.Detail)?.DataSetName is { Length: > 0 } detail ? detail :
        (Designer?.DataSources.Count == 1 ? Designer.DataSources[0].Name : null);

    public IEnumerable<DesignerField> Fields => Designer?.DataSources.FirstOrDefault(source =>
        string.Equals(source.Name, SourceName, StringComparison.OrdinalIgnoreCase))?.Fields ?? [];

    private CellRange? Rectangle()
    {
        if (Matrix || Invalid || owner.IsLocked || Focus is null) return null;
        var cells = Selected.ToArray();
        if (cells.Length == 0 || cells.Any(c => c.Content is TablixElement or IElementContainer { Children.Count: > 0 })) return null;
        var area = cells.Select(CellRange.Of).Aggregate((a, b) => a.Union(b));
        return cells.Sum(c => (long)c.RowSpan * c.ColumnSpan) ==
            (long)(area.Bottom - area.Top + 1) * (area.Right - area.Left + 1) ? area : null;
    }

    public bool CanCopy => Rectangle() is not null;
    public bool CanPaste => Clipboard is { } copy && Rectangle() is { } area &&
        copy.CanPaste(owner.Table, area.Top, area.Left);

    public void Copy()
    {
        Refresh();
        if (Rectangle() is not { } area)
        {
            Message = "Select a rectangular range in a flat table.";
            return;
        }
        Clipboard = FlatTablixRange.Copy(owner.Table, area.Top, area.Left,
            area.Bottom - area.Top + 1, area.Right - area.Left + 1);
        Copied?.Invoke(Clipboard);
        Message = "Range copied.";
    }

    public void Paste(CommandHistory? history)
    {
        Refresh();
        if (Clipboard is not { } copy || Rectangle() is not { } area ||
            !copy.CanPaste(owner.Table, area.Top, area.Left))
        {
            Message = "Cannot paste here. Check the range, table bounds and merged cells.";
            return;
        }
        Commit(history, copy.Paste(owner.Table, area.Top, area.Left));
        var first = Cells.First(c => c.RowIndex == area.Top && c.ColumnIndex == area.Left);
        Clear();
        SelectRange(new(area.Top, area.Left, area.Top + copy.Rows - 1, area.Left + copy.Columns - 1),
            _origin = CellRange.Of(first));
        Message = "Range pasted.";
        Changed?.Invoke();
    }

    public void SelectAll()
    {
        if (Cells.Count == 0) return;
        Clear();
        SelectRange(new(0, 0, Rows - 1, Columns - 1), _origin = CellRange.Of(Cells[0]));
    }

    public bool CanAssign(TablixCell cell) => !Invalid && !owner.IsLocked &&
        cell.Content is LabelElement or TextBoxElement &&
        (!Matrix || cell.RowIndex == 1 && cell.ColumnIndex > 0 && owner.CanEditMatrixMeasures);

    public void Assign(CommandHistory? history, string target, string name)
    {
        Refresh();
        var field = Fields.FirstOrDefault(f => f.Name == name);
        if (owner.IsLocked || Invalid || field is null) return;
        var before = (TablixElement)owner.ToElement();
        if (Matrix && target is ("row" or "column" or "value") && owner.CanEditMatrixMeasures)
        {
            var draft = new MatrixDraft(before, SourceName);
            if (target == "value") draft.AddValue(name, field.Type is not (DesignerFieldType.Number or DesignerFieldType.Money));
            else draft.AddGroup(target == "row", name);
            var command = new ElementSnapshotCommand(owner, before, draft.Build());
            if (history is null) command.Execute();
            else history.Push(command);
            Clear();
            Refresh();
            Changed?.Invoke();
            return;
        }

        var cell = Cells.FirstOrDefault(c => CellRange.Of(c).ToString() == target);
        if (cell is null || !CanAssign(cell)) return;
        string expression = $"Fields.{name}";
        if (Matrix)
        {
            var function = field.Type is DesignerFieldType.Number or DesignerFieldType.Money ? "Sum" : "Count";
            expression = $"{function}({expression})";
        }
        var content = cell.Content switch
        {
            TextBoxElement text => text with { Expression = expression },
            LabelElement label => label with { Text = cell.RowIndex < before.HeaderRowCount ? name : $"{{{expression}}}" },
            _ => cell.Content
        };
        var replacement = cell with { Content = content, MeasureTitle = Matrix ? name : cell.MeasureTitle };
        Commit(history, before with { Cells = new(before.Cells.Select(c => c == cell ? replacement : c)) });
        Clear();
        Select(Cells.First(c => c.RowIndex == cell.RowIndex && c.ColumnIndex == cell.ColumnIndex));
        Changed?.Invoke();
    }
}
