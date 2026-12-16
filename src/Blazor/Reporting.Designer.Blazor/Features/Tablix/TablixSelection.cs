using Microsoft.AspNetCore.Components.Web;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

internal sealed partial class TablixSelection(ElementViewModel owner)
{
    private readonly HashSet<(int Row, int Column)> _selected = [];
    private TablixElement? _source;
    private CellRange _origin;
    public ElementViewModel Owner => owner;
    public Func<KeyboardEventArgs, Task>? Shortcut { get; set; }
    public Action? ShowPanel { get; set; }
    public Action? Changed { get; set; }
    public bool Expanded { get; set; }
    public bool ExtendNext { get; set; }
    public bool Matrix => owner.TablixIsMatrix;
    public IReadOnlyList<TablixCell> Cells { get; private set; } = [];
    public IReadOnlyList<ElementViewModel> Targets { get; private set; } = [];
    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public bool Invalid { get; private set; }
    public CellRange? Focus { get; private set; }
    public string Address { get; private set; } = "";
    public IEnumerable<TablixCell> Selected => Cells.Where(Contains);
    public bool Contains(TablixCell cell) => _selected.Contains((cell.RowIndex, cell.ColumnIndex));

    public void Refresh()
    {
        var table = owner.Table;
        if (ReferenceEquals(table, _source)) return;
        var template = new FlatTablixTemplate(table);
        if (_source is not null && (_source.HeaderRowCount != table.HeaderRowCount ||
            _source.DetailRowCount != table.DetailRowCount || _source.Cells.Count != table.Cells.Count ||
            template.Columns != Columns))
        {
            Clear();
        }
        Message = null;
        _merge = null;
        _source = table;
        Invalid = template.HasInvalidRows || template.HasInvalidSpans ||
            template.Columns > ElementViewModel.MaxDesignerColumns ||
            (long)template.HeaderRows + template.DetailRows > FlatTablixEditor.MaximumAxisLength;
        Cells = Invalid ? [] : template.Cells;
        Columns = Invalid ? 0 : template.Columns;
        Rows = Invalid ? 0 : template.HeaderRows + template.DetailRows;
        if (Focus is null) return;
        var contents = Cells.Select(c => c.Content).ToHashSet(ReferenceEqualityComparer.Instance);
        if (Targets.Any(t => !contents.Contains(t.CellSource)))
        {
            if (Selected.Count() == _selected.Count && Selected.Any(c => CellRange.Of(c) == Focus))
            {
                Bind(Address);
            }
            else
            {
                Clear();
            }
        }
    }

    public void ReplaceText(CommandHistory? history, string value)
    {
        if (Targets.Count == 0 || Targets.Any(t => t.Kind is not (DesignerElementKind.Label or DesignerElementKind.TextBox))) return;
        Formatting.SelectionEdit.Apply(Targets, history, "Edit cell text", item =>
        {
            if (item.Kind == DesignerElementKind.Label) item.Text = value;
            else item.Expression = value;
        });
        Refresh();
        Changed?.Invoke();
    }

    public void Clear()
    {
        AxisRow = AxisColumn = null;
        Message = null;
        _merge = null;
        Focus = null;
        ExtendNext = false;
        _selected.Clear();
        Targets = [];
        Address = "";
    }

    public void Select(TablixCell cell, bool extend = false, bool toggle = false)
    {
        AxisRow = AxisColumn = null;
        var bounds = CellRange.Of(cell);
        if (toggle)
        {
            var key = (cell.RowIndex, cell.ColumnIndex);
            if (!_selected.Add(key)) _selected.Remove(key);
            if (_selected.Count == 0)
            {
                Clear();
                return;
            }
            Focus = _origin = Contains(cell) ? bounds : CellRange.Of(Selected.First());
            Bind(string.Join(", ", Selected.Select(c => CellRange.Of(c))));
            return;
        }
        if (!(extend || ExtendNext) || Focus is null) _origin = bounds;
        ExtendNext = false;
        SelectRange(_origin.Union(bounds), bounds);
    }

    public void SelectAxis(int index, bool row)
    {
        var range = row ? new CellRange(index, 0, index, Columns - 1) : new CellRange(0, index, Rows - 1, index);
        var first = Cells.FirstOrDefault(c => range.Intersects(CellRange.Of(c)));
        if (index < 0 || index >= (row ? Rows : Columns)) return;
        Clear();
        AxisRow = row ? index : null;
        AxisColumn = row ? null : index;
        if (first is not null) SelectRange(range, _origin = CellRange.Of(first));
        else Address = range.ToString();
    }

    private void SelectRange(CellRange range, CellRange focus)
    {
        Focus = focus;
        range = range.Expand(Cells);
        _selected.Clear();
        foreach (var cell in Cells.Where(c => range.Intersects(CellRange.Of(c))))
        {
            _selected.Add((cell.RowIndex, cell.ColumnIndex));
        }
        Bind(range.ToString());
    }

    private void Bind(string address)
    {
        Message = null;
        _merge = null;
        Address = address;
        Targets = Selected.All(c => c.Content is not null)
            ? Selected.Select(c => owner.CreateCellTarget(c)).ToArray() : [];
    }

    public void Move(string key, bool extend)
    {
        if (Focus is not { } current)
        {
            if (Cells.Count > 0) Select(Cells[0]);
            return;
        }
        var candidates = Cells.Select(c => (Cell: c, Area: CellRange.Of(c)));
        var next = candidates.Where(p => key switch
        {
            "Home" or "End" => p.Area.Top <= current.Top && p.Area.Bottom >= current.Top,
            "ArrowLeft" => p.Area.Right < current.Left && p.Area.Top <= current.Top && p.Area.Bottom >= current.Top,
            "ArrowRight" => p.Area.Left > current.Right && p.Area.Top <= current.Top && p.Area.Bottom >= current.Top,
            "ArrowUp" => p.Area.Bottom < current.Top && p.Area.Left <= current.Left && p.Area.Right >= current.Left,
            "ArrowDown" => p.Area.Top > current.Bottom && p.Area.Left <= current.Left && p.Area.Right >= current.Left,
            _ => false,
        }).OrderBy(p => key switch
        {
            "Home" => p.Area.Left,
            "End" => -p.Area.Right,
            "ArrowLeft" => -p.Area.Right,
            "ArrowRight" => p.Area.Left,
            "ArrowUp" => -p.Area.Bottom,
            _ => p.Area.Top,
        }).FirstOrDefault().Cell;
        if (next is not null) Select(next, extend);
    }
}
