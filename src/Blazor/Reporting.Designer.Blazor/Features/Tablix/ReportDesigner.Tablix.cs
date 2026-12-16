using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private TablixSelection? _tableSelection;
    private Reporting.Elements.FlatTablixRange? _copiedRange;

    private TablixSelection? ActiveGrid
    {
        get
        {
            if (State.SelectedElements.Count != 1 ||
                State.SelectedElement is not { Kind: DesignerElementKind.Tablix, IsLocked: false } owner)
            {
                return _tableSelection = null;
            }
            if (_tableSelection?.Owner != owner)
            {
                _tableSelection = new(owner)
                {
                    Shortcut = OnKeyDown,
                    Designer = State,
                    Clipboard = _copiedRange,
                    Copied = range => _copiedRange = range
                };
                _tableSelection.Changed = GridChanged;
                _tableSelection.ShowPanel = () =>
                {
                    if (_phone || _compact) ShowPanel("properties");
                    GridChanged();
                };
            }
            _tableSelection.Refresh();
            return _tableSelection;
        }
    }

    private void OpenGrid()
    {
        if (ActiveGrid is not { } grid) return;
        grid.Expanded = true;
        GridChanged();
    }

    private void GridChanged()
    {
        _rightPanel?.ShowProperties(resetFilter: false);
        StateHasChanged();
    }

    private IReadOnlyList<ElementViewModel> PropertyTargets =>
        ActiveGrid is { Targets.Count: > 0 } grid ? grid.Targets : State.SelectedElements;

    private ElementViewModel? PropertyTarget => ActiveGrid is { Targets.Count: > 0 } grid
        ? grid.Targets[0] : State.SelectedElement;

    private string? PropertyCaption
    {
        get
        {
            if (ActiveGrid is not { Focus: { } focus } grid) return CurrentBandLabel;
            var section = grid.Matrix ? "Matrix" : focus.Top < grid.Owner.Table.HeaderRowCount ? "Header" : "Detail";
            return $"{T("Table")} › {T(section)} › {grid.Address}";
        }
    }
}
