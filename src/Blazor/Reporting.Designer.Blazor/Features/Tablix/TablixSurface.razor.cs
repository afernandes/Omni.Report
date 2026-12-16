using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

public partial class TablixSurface
{
    [CascadingParameter] internal TablixSelection Grid { get; set; } = default!;
    [CascadingParameter] public CommandHistory? History { get; set; }
    [Parameter] public bool Expanded { get; set; }
    [Parameter] public double Zoom { get; set; } = 1;

    private readonly string _id = $"grid-{Guid.NewGuid():N}";
    private ElementReference _surface;
    private ElementReference _input;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    private bool _reveal;
    private bool _restoreFocus;
    private bool _focusInput;
    private CellRange? _editing;
    private string _draft = "";
    private long? _drag;
    private string CellId(CellRange area) => $"{_id}-{area.Top}-{area.Left}";
    private string? ActiveId => Grid.Focus is { } focus ? CellId(focus) : null;
    private bool Editable => Grid.Targets.Count == 1 && Grid.Targets[0].Kind is DesignerElementKind.Label or DesignerElementKind.TextBox;

    private string Tracks
    {
        get
        {
            var weights = FlatTablixTemplate.ResolveWeights(Grid.Owner.Table.ColumnWidths, Grid.Columns);
            double min = weights.Min();
            var columns = weights.Select(weight =>
                $"minmax(0,{(weight / min).ToString(CultureInfo.InvariantCulture)}fr)");
            var rows = Grid.Matrix ? $"repeat({Grid.Rows},minmax(var(--cell-height),1fr))"
                : string.Join(" ", Enumerable.Range(0, Grid.Rows).Select(i => RowTrack(i)));
            return $"--columns:{Grid.Columns};grid-template-columns:var(--row-axis,var(--axis)) {string.Join(" ", columns)};" +
                $"grid-template-rows:var(--axis) {rows};";
        }
    }

    private string Caption(TablixCell cell)
    {
        var value = cell.Content switch
        {
            LabelElement label => label.Text,
            TextBoxElement text => text.Expression,
            null => "—",
            _ => cell.Content.Name ?? cell.Content.GetType().Name,
        };
        return string.IsNullOrWhiteSpace(cell.MeasureTitle) ? value : $"{cell.MeasureTitle} · {value}";
    }

    private bool Compact => Grid.Owner.Height.ToMm() * 720 / 210 < 20 + Grid.Rows * 16 ||
        Grid.Owner.Width.ToMm() * 720 / 210 < 20 + Grid.Columns * 32;

    private void Expand()
    {
        Grid.Expanded = true;
        Grid.Changed?.Invoke();
    }

    private void Exit()
    {
        Grid.Clear();
        Grid.Expanded = false;
        Grid.Changed?.Invoke();
    }

    private void EnterGrid()
    {
        if (Grid.Focus is null && Grid.AxisRow is null && Grid.AxisColumn is null && Grid.Cells.Count > 0)
        {
            Grid.Select(Grid.Cells[0]);
            Grid.Changed?.Invoke();
        }
    }

    private async Task Axis(int index, bool row)
    {
        Grid.SelectAxis(index, row);
        Grid.Changed?.Invoke();
        await _surface.FocusAsync(true);
    }

    private async Task Press(TablixCell cell, PointerEventArgs e)
    {
        if (e.Button != 0) return;
        CancelEdit();
        _drag = e.PointerType == "mouse" && !e.CtrlKey && !e.MetaKey ? e.PointerId : null;
        Grid.Select(cell, e.ShiftKey, e.CtrlKey || e.MetaKey);
        Grid.Changed?.Invoke();
        await _surface.FocusAsync(true);
    }

    private void Drag(TablixCell cell, PointerEventArgs e)
    {
        if (_drag != e.PointerId || e.Buttons != 1 || _editing is not null) return;
        Grid.Select(cell, extend: true);
        Grid.Changed?.Invoke();
    }

    private async Task KeyDown(KeyboardEventArgs e)
    {
        if (Grid.Shortcut is { } shortcut && (e.Key == "F5" || e.Key == "F8" && Editable ||
            (e.CtrlKey || e.MetaKey) && e.Key.ToLowerInvariant() is "s" or "k" or "o" or "p" or "l" or "/"))
        {
            await shortcut(e);
            Grid.Changed?.Invoke();
            return;
        }
        if (e.CtrlKey || e.MetaKey)
        {
            if (e.Key is "c" or "C") Grid.Copy();
            else if (e.Key is "v" or "V") Grid.Paste(History);
            else if (e.Key is "a" or "A") Grid.SelectAll();
            else if (e.Key is "z" or "Z" && !e.ShiftKey) History?.Undo();
            else if (e.Key is "y" or "Y" or "z" or "Z") History?.Redo();
            else return;
            Grid.Refresh();
            _restoreFocus = true;
        }
        else if (e.Key.StartsWith("Arrow", StringComparison.Ordinal) || e.Key is "Home" or "End")
        {
            Grid.Move(e.Key, e.ShiftKey);
            _reveal = true;
        }
        else if (e.Key is "F2" or "Enter")
        {
            StartEdit();
        }
        else if (e.Key == "Escape")
        {
            Exit();
            return;
        }
        else if (e.Key == "ContextMenu" || e.Key == "F10" && e.ShiftKey)
        {
            await OpenActions();
        }
        else if (e.Key == "Delete")
        {
            ChangeText("");
            return;
        }
        else
        {
            return;
        }
        Grid.Changed?.Invoke();
    }

    private void StartEdit()
    {
        if (!Editable) return;
        _editing = Grid.Focus;
        var item = Grid.Targets[0];
        _draft = item.Kind == DesignerElementKind.Label ? item.Text : item.Expression;
        _focusInput = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusChoice)
        {
            _focusChoice = false;
            if (_pending is not null && ReferenceEquals(_pending, Grid.MergePlan)) await _choice.FocusAsync();
        }
        if (_restoreFocus && Grid.Cells.Count > 0)
        {
            _restoreFocus = false;
            await _surface.FocusAsync(true);
        }
        if (_reveal && ActiveId is { } id)
        {
            _reveal = false;
            await Js.InvokeVoidAsync("omniDesigner.revealGridCell", _surface, id);
        }
        if (!_focusInput) return;
        _focusInput = false;
        if (_editing is not null) await _input.FocusAsync();
    }

    private void CancelEdit() => _editing = null;

    private async Task EditKey(KeyboardEventArgs e)
    {
        if (e.Key is not ("Enter" or "Escape")) return;
        if (e.Key == "Enter" && Grid.Focus == _editing) ChangeText(_draft);
        CancelEdit();
        await _surface.FocusAsync(true);
    }

    private void ChangeText(string value) => Grid.ReplaceText(History, value);
}
