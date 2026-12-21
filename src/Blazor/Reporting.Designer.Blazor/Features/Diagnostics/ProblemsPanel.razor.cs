using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Groups;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout.Analysis;

namespace Reporting.Designer.Blazor.Features.Diagnostics;

public partial class ProblemsPanel
{
    [Inject] private IEnumerable<IDesignerPanel> Panels { get; set; } = [];
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public IReadOnlyList<ReportIssue> Issues { get; set; } = [];
    [Parameter] public IEnumerable<string> Output { get; set; } = [];
    [Parameter] public EventCallback Analyze { get; set; }
    [Parameter] public EventCallback Close { get; set; }
    [Parameter] public EventCallback<ReportIssue> Reveal { get; set; }
    [Parameter] public EventCallback<ReportIssue> Fix { get; set; }

    private string _origin = "";
    private string _severity = "";
    private int _tab;
    private string? _active;
    private ElementReference _analyzeButton;
    private ReportIssue? _confirm;
    private IEnumerable<ReportIssue> Filtered => Issues.Where(i =>
        (_origin.Length == 0 || i.Origin == _origin) && (_severity.Length == 0 || i.Severity.ToString() == _severity));

    private string Location(ElementViewModel item)
    {
        if (GroupEdit.Band(State.Report, item) is not { } band) return item.Name ?? T(item.KindLabel);
        var parts = new List<string> { GetBandLabel(band) };
        foreach (var node in GroupEdit.Path(item))
        {
            var siblings = node.ParentElement?.Children ?? band.Elements;
            parts.Add(string.IsNullOrWhiteSpace(node.Name)
                ? $"{T(node.KindLabel)} {siblings.IndexOf(node) + 1}"
                : node.Name);
        }
        return string.Join(" › ", parts);
    }

    private async Task Confirm(ReportIssue issue)
    {
        if (_confirm != issue) { _confirm = issue; return; }
        _confirm = null;
        await _analyzeButton.FocusAsync(preventScroll: true);
        await Fix.InvokeAsync(issue);
    }
}
