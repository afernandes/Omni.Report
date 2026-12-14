using FluentAssertions;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// A conditional-format rule can carry a gradient fill (BackgroundColor → BackgroundGradientEndColor along BackgroundGradient).
/// The render path already honours it (StyleResolver.Merge, #179); this verifies the Designer rule VM round-trips
/// the gradient through ToElement/FromElement so the editor's new inputs persist.
/// </summary>
public class ConditionalFormatGradientTests
{
    private static readonly Color Red = Color.FromRgb(255, 0, 0);
    private static readonly Color Blue = Color.FromRgb(0, 0, 255);

    private static ElementViewModel TextBoxVm() => ElementViewModel.FromElement(new TextBoxElement
    {
        Id = "tb",
        Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(50), Unit.FromMm(10)),
        Expression = "x",
    });

    [Fact]
    public void Clone_NestedConditionalGradient_PreservesIndependentRuleAndExpression()
    {
        var container = new ElementViewModel(DesignerElementKind.Rectangle, "box");
        var child = TextBoxVm();
        child.SetPropertyExpression("Visible", "Fields.Total > 0");
        var end = Color.Semantic("Primary", Blue);
        child.ConditionalFormats.Add(new ConditionalFormatRule
        {
            Condition = "Fields.Total > 100",
            BackgroundColor = Red,
            BackgroundGradientEndColor = end,
            BackgroundGradient = BackgroundGradientType.Angled,
            BackgroundGradientAngle = 37
        });
        container.AttachChild(child);

        var copy = Assert.Single(container.Clone().Children);
        var rule = Assert.Single(copy.ConditionalFormats);
        Assert.Equal(end, rule.BackgroundGradientEndColor);
        Assert.Equal(BackgroundGradientType.Angled, rule.BackgroundGradient);
        Assert.Equal("Fields.Total > 100", rule.Condition);
        Assert.Equal("Fields.Total > 0", copy.GetPropertyExpression("Visible"));
        rule.BackgroundGradientAngle = 90;
        copy.SetPropertyExpression("Visible", null);
        Assert.Equal(37, child.ConditionalFormats[0].BackgroundGradientAngle);
        Assert.Equal("Fields.Total > 0", child.GetPropertyExpression("Visible"));
    }

    [Fact]
    public void A_conditional_format_gradient_survives_to_element_and_back()
    {
        var vm = TextBoxVm();
        vm.ConditionalFormats.Add(new ConditionalFormatRule
        {
            Condition = "Fields.Total < 0",
            BackgroundColor = Red,
            BackgroundGradientEndColor = Blue,
            BackgroundGradient = BackgroundGradientType.TopBottom,
        });

        var element = vm.ToElement();
        var cf = element.ConditionalFormats.First();
        cf.Style.BackgroundColor.Should().Be(Red);
        cf.Style.BackgroundGradientEndColor.Should().Be(Blue);
        cf.Style.BackgroundGradient.Should().Be(BackgroundGradientType.TopBottom);

        // Round-trip back into a rule VM.
        var back = ElementViewModel.FromElement(element).ConditionalFormats.First();
        back.BackgroundGradientEndColor.Should().Be(Blue);
        back.BackgroundGradient.Should().Be(BackgroundGradientType.TopBottom);
    }
}
