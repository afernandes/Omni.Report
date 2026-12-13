using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

public partial class ReplaceColorsDialog
{
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public EventCallback OnClose { get; set; }

    private static readonly HashSet<ColorScope> All = [.. Enum.GetValues<ColorScope>()];
    private readonly HashSet<ColorScope> _scopes = [.. All.Where(s => s != ColorScope.Styles)];
    private Color _source;
    private Color _destination;
    private ColorReplacement _all = new();
    private ColorReplacement _plan = new();

    protected override void OnInitialized()
    {
        var first = State.SelectedElements.Concat(State.Report.AllElements())
            .FirstOrDefault(item => !Features.Commands.SelectionCommands.IsProtected(item) &&
                ((!item.IsForeColorInherited && !SelectionEdit.IsBound(item, "Style.ForeColor")) ||
                 (item.BackgroundColor.HasValue && !SelectionEdit.IsBound(item, "Style.BackgroundColor"))));
        _source = first is null ? ReportColorCollector.Collect(State.Report).FirstOrDefault(Color.Black)
            : !first.IsForeColorInherited && !SelectionEdit.IsBound(first, "Style.ForeColor")
                ? first.ForeColor : first.BackgroundColor!.Value;
        _destination = _source;
        Refresh();
    }

    [CascadingParameter] private DesignerResources? Resources { get; set; }

    private string Opacity(Color color) => $"{color.Resolve(Resources?.Palette).A * 100d / 255:0.#}%";

    private static string ScopeLabel(ColorScope scope) => scope switch
    {
        ColorScope.Backgrounds => "Backgrounds and fills",
        ColorScope.Styles => "Named styles",
        _ => scope.ToString()
    };

    private void Refresh()
    {
        _all = ColorReplacement.Plan(State.Report, _source, _destination, All, countOnly: true);
        _plan = ColorReplacement.Plan(State.Report, _source, _destination, _scopes);
    }

    private void SetSource(Color? color)
    {
        if (color.HasValue) _source = color.Value;
        Refresh();
    }

    private void SetDestination(Color? color)
    {
        if (color.HasValue) _destination = color.Value;
        Refresh();
    }

    private void Swap()
    {
        (_source, _destination) = (_destination, _source);
        Refresh();
    }

    private void Toggle(ColorScope scope)
    {
        if (!_scopes.Remove(scope)) _scopes.Add(scope);
        Refresh();
    }

    private async Task ApplyAsync()
    {
        var previous = _plan.Count;
        Refresh();
        if (_plan.Count == 0 || _plan.Count != previous) return;
        _plan.Apply(State.History);
        await OnClose.InvokeAsync();
    }
}
