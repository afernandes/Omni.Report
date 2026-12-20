using Reporting.Paper;

namespace Reporting.Designer.Blazor.Components;

internal sealed class WatermarkRuleDraft(WatermarkRule rule)
{
    public string? Name { get; set; } = rule.Name;
    public string? Condition { get; set; } = rule.Condition;
    public string Mode { get; set; } = char.IsAsciiDigit(rule.Pages.Selection[0]) ? "Range" : rule.Pages.Selection;
    public string Range { get; set; } = char.IsAsciiDigit(rule.Pages.Selection[0]) ? rule.Pages.Selection : "1";

    public WatermarkRule Build()
    {
        var pages = new WatermarkPages(Mode == "Range" ? Range : Mode);
        if (Mode == "Range" && !char.IsAsciiDigit(pages.Selection[0])) throw new FormatException();
        return new WatermarkRule(pages, string.IsNullOrEmpty(Name) ? null : Name,
            string.IsNullOrWhiteSpace(Condition) ? null : Condition);
    }
}
