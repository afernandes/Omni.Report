using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Formatting;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Commits one absolute orientation to the original selection as a single undo step.</summary>
    [JSInvokable]
    public bool RotateSelection(string[] ids, double angle)
    {
        var items = State.SelectedElements;
        if (State.IsPreviewing || ids.Length != items.Count ||
            !ids.ToHashSet(StringComparer.Ordinal).SetEquals(items.Select(item => item.Id)))
        {
            return false;
        }
        return RotationSelection.Apply(items, State.History, angle);
    }
}
