using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PropertyExpressionFilterTests : BunitContext
{
    public PropertyExpressionFilterTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Filter_CollapsedCompound_ShowsBoundMemberAndPreservesDisclosureState()
    {
        const string path = "Style.Border.Top.Color";
        var element = ElementViewModel.FromElement(new LabelElement { Text = "Order" });
        element.SetPropertyExpression(path, "'#123456'");
        string? edited = null;
        var panel = Render<RightPanel>(p => p.Add(x => x.Report, new ReportDefinitionViewModel("Orders"))
            .Add(x => x.Selected, element).Add(x => x.Selection, [element])
            .Add(x => x.OnOpenExpressionEditor, value => edited = value));
        var toggle = panel.Find(".expression-filter-toggle input");

        Assert.Equal("false", panel.Find("[data-expand='Style.Border']").GetAttribute("aria-expanded"));
        toggle.Change(true);
        var row = Assert.Single(panel.FindAll(".expression-filtered .prop-row.is-bound"));
        Assert.Equal(path, row.GetAttribute("data-property"));
        Assert.Equal("Border › Top", row.QuerySelector(".property-context")!.TextContent);
        Assert.Contains("Expression in use", row.QuerySelector(".property-fx")!.GetAttribute("aria-label"));
        row.QuerySelector(".property-fx")!.Click();
        Assert.Equal(path, edited);
        row.QuerySelector("[title='Remove expression (use fixed value)']")!.Click();
        Assert.Empty(panel.FindAll(".expression-filtered .prop-row.is-bound"));
        Assert.Empty(element.PropertyExpressions);

        toggle.Change(false);
        Assert.Equal("false", panel.Find("[data-expand='Style.Border']").GetAttribute("aria-expanded"));
        Assert.All(panel.FindAll(".prop-row[data-property]"), r => Assert.Single(r.QuerySelectorAll(".property-fx")));
    }

    [Fact]
    public void ClearFilter_LastBindingRemoved_RestoresPreviouslyOpenBorderSide()
    {
        var element = ElementViewModel.FromElement(new LabelElement { Text = "Order" });
        element.SetPropertyExpression("Style.Border.Top.Color", "'#123456'");
        var panel = Render<RightPanel>(p => p.Add(x => x.Report, new ReportDefinitionViewModel("Orders"))
            .Add(x => x.Selected, element).Add(x => x.Selection, [element]));
        panel.Find("[data-expand='Style.Border']").Click();
        panel.Find("[data-expand='Style.Border.Right']").Click();
        var toggle = panel.Find(".expression-filter-toggle input");
        toggle.Change(true);
        panel.Find("[data-property='Style.Border.Top.Color'] [title='Remove expression (use fixed value)']").Click();
        toggle.Change(false);

        Assert.Equal("true", panel.Find("[data-expand='Style.Border.Right']").GetAttribute("aria-expanded"));
        Assert.Equal("false", panel.Find("[data-expand='Style.Border.Top']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task Filter_PrimaryExpression_TracksContentAndSelectionWithoutCreatingABinding()
    {
        var report = new ReportDefinitionViewModel("Orders");
        var box = ElementViewModel.FromElement(new TextBoxElement { Expression = "Fields.Total" });
        var panel = Render<RightPanel>(p => p.Add(x => x.Report, report)
            .Add(x => x.Selected, box).Add(x => x.Selection, [box]));
        panel.Find(".expression-filter-toggle input").Change(true);

        Assert.Equal("Expression", Assert.Single(panel.FindAll(".expression-filtered .is-bound")).GetAttribute("data-property"));
        await panel.InvokeAsync(() => box.Expression = string.Empty);
        Assert.Empty(panel.FindAll(".expression-filtered .is-bound"));
        Assert.Empty(box.PropertyExpressions);

        var label = ElementViewModel.FromElement(new LabelElement { Text = "Fields.Total" });
        label.SetPropertyExpression("Visible", "true");
        panel.Render(p => p.Add(x => x.Report, report).Add(x => x.Selected, label).Add(x => x.Selection, [label]));
        Assert.Equal("Visible", Assert.Single(panel.FindAll(".expression-filtered .is-bound")).GetAttribute("data-property"));
    }
}
