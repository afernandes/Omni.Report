using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PropertyCategoryTests : BunitContext
{
    public PropertyCategoryTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Render_Label_ProvidesIndependentDisclosuresForAvailableCategories()
    {
        var element = ElementViewModel.FromElement(new LabelElement { Text = "Order" });
        var grid = Render<PropertyGrid>(parameters => parameters.Add(x => x.Element, element));

        var sections = grid.FindAll("omni-property-category > details");
        Assert.NotEmpty(sections);
        Assert.Equal(grid.FindAll(".prop-section-head").Count, sections.Count);
        Assert.All(sections, section =>
        {
            Assert.False(section.HasAttribute("name"));
            Assert.NotNull(section.QuerySelector(":scope > summary > .count"));
            Assert.NotEmpty(section.QuerySelectorAll(":scope > .prop-section-body .prop-row"));
        });

        var layout = sections.Single(section => section.QuerySelector(".prop-category-title")!.TextContent == "Layout");
        Assert.Equal(4, layout.QuerySelectorAll(":scope > .prop-section-body > .prop-row").Length);
    }

    [Fact]
    public void ChangeAction_Hyperlink_AddsAndRemovesUrlInsideItsCategory()
    {
        var element = ElementViewModel.FromElement(new LabelElement { Text = "Order" });
        var grid = Render<PropertyGrid>(parameters => parameters.Add(x => x.Element, element));
        const string rows = ".prop-section-body:has(> [data-property='Action']) > .prop-row";

        Assert.Equal(3, grid.FindAll(rows).Count);
        grid.Find("button[title='Hyperlink']").Click();
        Assert.Equal(4, grid.FindAll(rows).Count);
        Assert.Single(grid.FindAll($"{rows}[data-property='Action.Hyperlink']"));
        grid.Find("button[title='No action']").Click();
        Assert.Equal(3, grid.FindAll(rows).Count);
    }
}
