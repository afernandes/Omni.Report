using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class MultiSelectionPanel
{
    [Parameter] public ReportDefinitionViewModel? Report { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<ElementViewModel> Selection { get; set; } = [];

    [CascadingParameter] public CommandHistory? History { get; set; }
    [CascadingParameter] private PropertyEditing.PropertyViewOptions? View { get; set; }
    [Parameter] public EventCallback<string> EditExpression { get; set; }
    private PropertySelection _properties = default!;
    private bool _warning;

    private void Set(Services.PropertyGridDescriptor property, object? value)
    {
        _warning = !_properties.Set(property, value);
        Refresh();
    }

    private void Reset(Services.PropertyGridDescriptor[] fields)
    {
        _warning = !_properties.Reset(fields.Where(p => !_properties.IsBound(p)));
        Refresh();
    }

    private void Refresh()
    {
        if (Selection.Count < 2) return;
        _properties = new(Selection.ToArray(), Report ?? new ReportDefinitionViewModel("Selection"), History);
        StateHasChanged();
    }

    private readonly HashSet<ElementViewModel> _subscribed = new();

    protected override void OnParametersSet()
    {
        _properties = new(Selection.ToArray(), Report ?? new ReportDefinitionViewModel("Selection"), History);
        // Subscribe/unsubscribe per-element so any external mutation re-renders the panel.
        var current = new HashSet<ElementViewModel>(Selection);
        foreach (var stale in _subscribed.Except(current).ToArray())
        {
            stale.Changed -= Refresh;
            _subscribed.Remove(stale);
        }
        foreach (var added in current.Except(_subscribed).ToArray())
        {
            added.Changed += Refresh;
            _subscribed.Add(added);
        }
    }

    public void Dispose()
    {
        foreach (var e in _subscribed)
        {
            e.Changed -= Refresh;
        }
        _subscribed.Clear();
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────
    private void LockSelection() => SelectionEdit.Apply(Selection, History, "Lock selection", item => item.IsLocked = true);

    private void ApplyArrange(Arrange.Op op)
    {
        if (Selection.Count < 2 || Selection.Any(e => Features.Commands.SelectionCommands.IsProtected(e)
            || SelectionEdit.IsBound(e, "Bounds")))
        {
            return;
        }
        var positions = Arrange.Compute(op, Selection.Select(e => e.Bounds).ToList());
        var changes = new List<IDesignerCommand>();
        for (var i = 0; i < Selection.Count; i++)
        {
            var item = Selection[i];
            var area = BandDesignArea.For(Report, item);
            var x = area?.FitX(positions[i].X, item.Width) ?? positions[i].X;
            var y = area?.FitY(positions[i].Y, item.Height) ?? positions[i].Y;
            if (x != item.X || y != item.Y) changes.Add(new MoveElementCommand(item, x, y));
        }
        if (changes.Count == 0) return;
        var action = new CompositeCommand("Arrange selection", changes);
        if (History is null) action.Execute();
        else History.Push(action);
    }

    private string KindsBreakdown()
    {
        var groups = Selection.GroupBy(e => e.Kind).OrderByDescending(g => g.Count()).ToArray();
        if (groups.Length == 1)
        {
            return $"{groups[0].Count()}× {T(groups[0].First().KindLabel)}";
        }
        return string.Join(" · ", groups.Select(g => $"{g.Count()}× {T(g.First().KindLabel)}"));
    }
}
