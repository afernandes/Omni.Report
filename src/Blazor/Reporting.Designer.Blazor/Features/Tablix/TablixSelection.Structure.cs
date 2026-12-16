using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

internal sealed partial class TablixSelection
{
    public int? AxisRow { get; private set; }
    public int? AxisColumn { get; private set; }
    public bool CanChangeHeights => !Invalid && !Matrix && !owner.IsLocked &&
        !owner.Bindings.IsBound(nameof(TablixElement.RowHeights));

    public void ResizeRow(CommandHistory? history, int row, double heightMm)
    {
        if (!CanChangeHeights || row < 0 || row >= Rows || !double.IsFinite(heightMm) ||
            heightMm is < 0.1 or > 10000 || FlatTablixTemplate.HeightMm(owner.Table, row) == heightMm)
        {
            return;
        }
        Commit(history, new FlatTablixEditor(owner.Table).ResizeRow(row, heightMm));
        Changed?.Invoke();
    }

    public bool CanChangeWidths => !Invalid && !Matrix && Columns > 1 &&
        !owner.Bindings.IsBound(nameof(TablixElement.ColumnWidths));

    public (int First, int Last)? Span(bool row)
    {
        int? axis = row ? AxisRow : AxisColumn;
        if (axis.HasValue) return (axis.Value, axis.Value);
        if (Focus is null || AxisRow.HasValue || AxisColumn.HasValue) return null;
        var cells = Selected.ToArray();
        if (cells.Length == 0) return null;
        var range = cells.Select(CellRange.Of).Aggregate((a, b) => a.Union(b));
        if (Cells.Any(c => range.Intersects(CellRange.Of(c)) && !Contains(c))) return null;
        return row ? (range.Top, range.Bottom) : (range.Left, range.Right);
    }

    public bool CanRemove(bool row)
    {
        if (Span(row) is not { } span || span.First != span.Last) return false;
        return row ? span.First < owner.Table.HeaderRowCount || owner.Table.DetailRowCount > 1
            : CanChangeWidths;
    }

    public bool ChangeAxis(CommandHistory? history, bool row, string action)
    {
        if (Invalid || Matrix || owner.IsLocked || (row && !CanChangeHeights) || (!row && owner.Bindings.IsBound(nameof(TablixElement.ColumnWidths))))
            return false;
        if (row && action is "header" or "detail")
        {
            if (Rows >= FlatTablixEditor.MaximumAxisLength) return false;
            bool header = action == "header";
            int target = header ? owner.Table.HeaderRowCount : Rows;
            Commit(history, new FlatTablixEditor(owner.Table).InsertRow(
                header ? owner.Table.HeaderRowCount : owner.Table.DetailRowCount, header));
            SelectAxis(target, true);
            Changed?.Invoke();
            return true;
        }

        if (Span(row) is not { } span || action is not ("before" or "after" or "remove")) return false;
        bool remove = action == "remove";
        if (remove ? !CanRemove(row) : (row ? Rows : Columns) >= FlatTablixEditor.MaximumAxisLength)
            return false;

        int reference = action == "after" ? span.Last : span.First;
        int index = reference + (action == "after" ? 1 : 0);
        int headers = owner.Table.HeaderRowCount;
        var editor = new FlatTablixEditor(owner.Table);
        TablixElement result;
        if (row)
        {
            bool header = reference < headers;
            result = remove ? editor.RemoveRow(index) : editor.InsertRow(header ? index : index - headers, header);
        }
        else
        {
            result = remove ? editor.RemoveColumn(index) : editor.InsertColumn(index);
        }
        Commit(history, result);
        SelectAxis(Math.Min(index, (row ? Rows : Columns) - 1), row);
        Changed?.Invoke();
        return true;
    }

    public void Distribute(CommandHistory? history)
    {
        if (!CanChangeWidths || owner.IsLocked) return;
        var span = Span(false);
        var (first, last) = span is { } s && s.Last > s.First ? s : (0, Columns - 1);
        Commit(history, new FlatTablixEditor(owner.Table).DistributeColumns(first, last));
        Changed?.Invoke();
    }

    internal static double MinimumShare(double width, double pair, double total)
    {
        double pairWidth = width * pair / total;
        return pairWidth > 0 ? 5 / pairWidth : 1;
    }

    private double MinimumShare(int left)
    {
        if (!CanChangeWidths || left < 0 || left >= Columns - 1) return 1;
        var weights = FlatTablixTemplate.ResolveWeights(owner.Table.ColumnWidths, Columns);
        return MinimumShare(owner.Width.ToMm(), weights[left] + weights[left + 1], weights.Sum());
    }

    public void Resize(CommandHistory? history, int left, double fraction)
    {
        double minimum = MinimumShare(left);
        if (owner.IsLocked || !double.IsFinite(fraction) || minimum >= 0.5) return;
        Commit(history, new FlatTablixEditor(owner.Table).ResizeColumn(left, fraction, minimum));
        Changed?.Invoke();
    }

    private void Commit(CommandHistory? history, TablixElement result)
    {
        var before = (TablixElement)owner.ToElement();
        var after = before with
        {
            Cells = result.Cells,
            RowHeights = result.RowHeights,
            ColumnWidths = result.ColumnWidths,
            HeaderRowCount = result.HeaderRowCount,
            DetailRowCount = result.DetailRowCount,
        };
        if (before == after) return;
        var command = new ElementSnapshotCommand(owner, before, after);
        if (history is null) command.Execute();
        else history.Push(command);
        Refresh();
    }
}
