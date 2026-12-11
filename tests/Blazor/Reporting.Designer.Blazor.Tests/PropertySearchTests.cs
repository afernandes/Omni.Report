using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PropertySearchTests : BunitContext
{
    public PropertySearchTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Search_RefinedAfterKeyboardNavigation_ExecutesTheMatchingProperty()
    {
        IReadOnlyList<DesignerCommand> properties =
        [
            new("property:Style.Border.Top.Thickness", "Border › Top › Thickness", "Properties", "list-tree"),
            new("property:Style.Border.Right.Thickness", "Border › Right › Thickness", "Properties", "list-tree"),
        ];
        string? executed = null;
        var palette = Render<CommandPalette>(p => p.Add(x => x.Visible, true)
            .Add(x => x.LoadProperties, () => Task.FromResult(properties))
            .Add(x => x.OnExecute, id => executed = id));
        var input = palette.Find("[role=combobox]");
        input.Input("Thickness");
        Assert.Equal(2, palette.FindAll("[role=option]").Count);
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        Assert.Equal(properties[1].Id, palette.Find("[aria-selected=true]").GetAttribute("data-command-id"));

        input.Input("Style.Border.Top");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(properties[0].Id, executed);
    }

    [Fact]
    public void Reveal_NestedBorderProperty_ExpandsOnlyItsAncestorsAndRoutesEdits()
    {
        const string path = "Style.Border.Right.Thickness";
        var element = new ElementViewModel(DesignerElementKind.Label, "label");
        string? binding = null;
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element)
            .AddCascadingValue("RevealProperty", path)
            .Add(x => x.OnOpenExpressionEditor, target => binding = target));

        Assert.Equal("true", grid.Find("[data-expand='Style.Border.Right']").GetAttribute("aria-expanded"));
        Assert.Equal("false", grid.Find("[data-expand='Style.Border.Top']").GetAttribute("aria-expanded"));
        var row = grid.Find($"[data-property='{path}']");
        row.QuerySelector("input")!.Change("2.5");
        Assert.Equal(Unit.FromMm(2.5), element.ToElement().Style.Border!.Right.Thickness);
        row.QuerySelector(".property-fx")!.Click();
        Assert.Equal(path, binding);
    }
}
