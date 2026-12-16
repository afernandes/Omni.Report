using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix;

public partial class TablixSurface
{
    [Parameter] public IReadOnlyList<string> Sources { get; set; } = [];
    [Parameter] public string? DetailSource { get; set; }
    [Parameter] public bool InDetail { get; set; }

    private FlatTablixMerge? _pending;
    private int _keep = -1;
    private bool _focusChoice;
    private ElementReference _choice;

    private string DefaultSource
    {
        get
        {
            var name = !string.IsNullOrWhiteSpace(DetailSource) ? DetailSource
                : Sources.Count == 1 ? Sources[0] : null;
            return name is null ? T("Default dataset") : T("Default ({0})", name);
        }
    }

    private string Repetition => Grid.Owner.Table.DetailRowCount == 1
        ? T("Row {0} repeats for each record.", Grid.Rows)
        : T("Rows {0}–{1} repeat for each record.", Grid.Owner.Table.HeaderRowCount + 1, Grid.Rows);

    private void ChangeSource(ChangeEventArgs args)
    {
        if (SelectionEdit.Apply([Grid.Owner], History, "Change table source",
            item => item.TablixDataSet = args.Value?.ToString() ?? "", nameof(TablixElement.DataSetName)))
        {
            Grid.Refresh();
            Grid.Changed?.Invoke();
        }
    }

    private void RequestMerge()
    {
        if (Grid.MergePlan is not { Problem: null } plan) return;
        if (plan.Candidates.Count > 1)
        {
            _pending = plan;
            _keep = -1;
            _focusChoice = true;
            return;
        }
        _restoreFocus = _reveal = Grid.ApplyMerge(History, plan);
    }

    private void ConfirmMerge()
    {
        if (_pending is not { } plan || _keep < 0 || _keep >= plan.Candidates.Count) return;
        _reveal = Grid.ApplyMerge(History, plan, plan.Candidates[_keep]);
        CancelMerge();
    }

    private void CancelMerge()
    {
        _pending = null;
        _restoreFocus = true;
    }
}
