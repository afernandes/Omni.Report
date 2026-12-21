using Reporting.Designer.Blazor.Features.Groups;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class DesignerState
{
    internal ElementViewModel? EditingGroup { get; private set; }

    internal IEnumerable<ElementViewModel> EditableItems => EditingGroup is { } group
        ? group.Children : Report.Bands.SelectMany(band => band.Elements);

    internal void EnterGroup(ElementViewModel? group)
    {
        if (group is not null)
        {
            if (!GroupEdit.CanEnter(group) || GroupEdit.Band(Report, group) is not { } band) return;
            _activeBand = band;
        }
        EditingGroup = group;
        ClearSelection();
        RaiseChanged();
    }

    internal void LeaveGroup()
    {
        if (EditingGroup is { } group)
        {
            EditingGroup = group.ParentElement;
            SelectedElement = group;
        }
    }

    private void FollowSelection(ElementViewModel item)
    {
        EditingGroup = item.ParentElement;
        if (GroupEdit.Band(Report, item) is { } band) _activeBand = band;
    }
}
