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
    public void Favorites_NestedProperty_RetainsEditorAndRestoresCollapsedState()
    {
        var item = ElementViewModel.FromElement(new LabelElement { Text = "Order" });
        var panel = Render<RightPanel>(p => p.Add(x => x.Report, new ReportDefinitionViewModel("Orders"))
            .Add(x => x.Selected, item).Add(x => x.Selection, [item]));

        Assert.Empty(panel.FindAll(".property-views"));
        panel.Find("[data-expand='Style.Border']").Click();
        panel.Find("[data-expand='Style.Border.Top']").Click();
        const string star = "[data-property='Style.Border.Top.Color'] .property-star";
        panel.Find(star).Click();
        panel.Find("[data-expand='Style.Border']").Click();
        panel.Find(".property-filter").Change("favorites");
        var match = Assert.Single(panel.FindAll(".prop-row.is-match"));
        Assert.Equal("Style.Border.Top.Color", match.GetAttribute("data-property"));
        Assert.NotNull(match.QuerySelector(".property-fx"));
        Assert.Equal("true", panel.Find(star).GetAttribute("aria-pressed"));
        panel.Find(".property-sort").Click();
        Assert.Equal("true", panel.Find(".property-sort").GetAttribute("aria-pressed"));
        panel.Find(star).Click();
        Assert.Empty(panel.FindAll(".prop-row.is-match"));
        panel.Find(".property-filter").Change("all");
        Assert.Equal("false", panel.Find("[data-expand='Style.Border']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Modified_BoundProperty_ReportsOriginOnlyInTooltip()
    {
        var item = ElementViewModel.FromElement(new LabelElement { Text = "Order" });
        item.SetPropertyExpression("Visible", "false");
        var panel = Render<RightPanel>(p => p.Add(x => x.Report, new ReportDefinitionViewModel("Orders"))
            .Add(x => x.Selected, item).Add(x => x.Selection, [item]));
        panel.Find(".property-filter").Change("changed");
        var row = panel.Find(".is-match[data-property='Visible']");
        Assert.Contains("Expression", row.QuerySelector(".p-label")!.GetAttribute("title"));
        Assert.Null(row.QuerySelector(".expression-state"));
        Assert.NotNull(row.QuerySelector(".property-fx"));
    }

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
        var toggle = panel.Find(".property-filter");

        Assert.Equal("false", panel.Find("[data-expand='Style.Border']").GetAttribute("aria-expanded"));
        toggle.Change("bound");
        var row = Assert.Single(panel.FindAll(".expression-filtered .prop-row.is-bound"));
        Assert.Equal(path, row.GetAttribute("data-property"));
        Assert.Equal("Border › Top", row.QuerySelector(".property-context")!.TextContent);
        Assert.Contains("Expression in use", row.QuerySelector(".property-fx")!.GetAttribute("aria-label"));
        row.QuerySelector(".property-fx")!.Click();
        Assert.Equal(path, edited);
        row.QuerySelector("[title='Remove expression (use fixed value)']")!.Click();
        Assert.Empty(panel.FindAll(".expression-filtered .prop-row.is-bound"));
        Assert.Empty(element.PropertyExpressions);

        toggle.Change("all");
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
        var toggle = panel.Find(".property-filter");
        toggle.Change("bound");
        panel.Find("[data-property='Style.Border.Top.Color'] [title='Remove expression (use fixed value)']").Click();
        toggle.Change("all");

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
        panel.Find(".property-filter").Change("bound");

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
