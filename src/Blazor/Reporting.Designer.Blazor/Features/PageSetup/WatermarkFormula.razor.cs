using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions;
using Reporting.Paper;
using Reporting.Common;

namespace Reporting.Designer.Blazor.Components;

public partial class WatermarkFormula
{
    [Parameter, EditorRequired] public WatermarkDraft Draft { get; set; } = null!;
    [Parameter, EditorRequired] public DesignerState State { get; set; } = null!;
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    private bool _open;
    private readonly ExpressionCompiler _compiler = new();

    private string? Validate(string formula)
    {
        if (string.IsNullOrWhiteSpace(formula)) return null;
        try
        {
            var policy = new WatermarkPolicy
            {
                Rules = EquatableArray.Create(new WatermarkRule(WatermarkPages.All, null, formula))
            };
            _ = new WatermarkResolver(Draft.Report with
            {
                PageSetup = Draft.Report.PageSetup with { Form = null },
                Watermarks = policy
            }, _compiler);
            return null;
        }
        catch (Exception e) when (WatermarkDraft.IsInvalid(e))
        {
            return T("Check syntax. Use declared parameters, Page.Number or Page.Total.");
        }
    }

    private Task Apply(string? value)
    {
        _open = false;
        return ValueChanged.InvokeAsync(string.IsNullOrWhiteSpace(value) ? null : value);
    }
}
