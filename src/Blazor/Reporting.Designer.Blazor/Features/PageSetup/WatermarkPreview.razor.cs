using Microsoft.AspNetCore.Components;
using Reporting.Expressions;
using Reporting.Paper;
using Reporting.Parameters;

namespace Reporting.Designer.Blazor.Components;

public partial class WatermarkPreview
{
    [Parameter, EditorRequired] public WatermarkDraft Draft { get; set; } = null!;
    [Parameter, EditorRequired] public PageSetup Setup { get; set; } = null!;
    private readonly Dictionary<string, string?> _samples = new();
    private int _page = 1, _count = 5, _depth;
    private string? _result, _error;
    private PageWatermark? _mark;

    protected override void OnParametersSet() => Refresh();

    private string? Sample(ReportParameter parameter) => _samples.TryGetValue(parameter.Name, out var sample)
        ? sample : Convert.ToString(parameter.DefaultValue, Draft.Report.ResolveCulture());

    private void Change(string name, string? value)
    {
        _samples[name] = value;
        Refresh();
    }

    private void Refresh()
    {
        _error = null;
        if (_page < 1 || _count < _page)
        {
            _error = T("Choose a test page within the page count.");
            return;
        }
        try
        {
            var context = new ReportExpressionContext(culture: Draft.Report.ResolveCulture())
            {
                PageNumber = _page,
                TotalPages = _count
            };
            foreach (var p in Draft.Report.Parameters)
            {
                context.ParametersStore.Set(p.Name, _samples.TryGetValue(p.Name, out var sample)
                    ? Convert.ChangeType(sample, p.ValueType, context.Culture) : p.DefaultValue);
            }
            _mark = Draft.Resolver(Setup).Resolve(context, _depth, _page == _count, out var index, out var name);
            var group = Draft.Report.Groups.Take(_depth).LastOrDefault(g => Draft.Groups.ContainsKey(g.Name));
            var source = index.HasValue ? T("Rule {0}", index.Value + 1)
                : group is not null ? T("Group {0}", group.Name) : T("Default watermark");
            var winner = name ?? (index.HasValue ? T("Suppress watermark") : T("Fixed watermark"));
            if (_mark is not { Enabled: true })
            {
                _mark = null;
                winner += " · " + T("No watermark");
            }
            _result = $"{source} → {winner}";
        }
        catch (Exception e) when (WatermarkDraft.IsInvalid(e) || e is ExpressionEvaluationException or OverflowException or InvalidCastException)
        {
            _error = T("Check page rules, test parameters and embedded image keys.");
        }
    }
}
