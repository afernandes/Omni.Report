using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

internal sealed partial class TablixSelection
{
    private FlatTablixMerge? _merge;

    public FlatTablixMerge? MergePlan => Invalid || Matrix || owner.IsLocked || Focus is null
        ? null
        : _merge ??= new FlatTablixEditor(owner.Table).PlanMerge(Selected);

    public bool ApplyMerge(CommandHistory? history, FlatTablixMerge plan, TablixCell? keep = null)
    {
        Refresh();
        if (!ReferenceEquals(plan, MergePlan) || plan.Problem is not null ||
            (keep is null ? plan.Candidates.Count > 1 : !plan.Candidates.Any(c => ReferenceEquals(c, keep))))
        {
            return false;
        }

        int top = Selected.Min(c => c.RowIndex);
        int left = Selected.Min(c => c.ColumnIndex);
        Commit(history, plan.IsSplit ? plan.Split() : plan.Merge(keep));
        Select(Cells.First(c => c.RowIndex == top && c.ColumnIndex == left));
        Changed?.Invoke();
        return true;
    }
}
