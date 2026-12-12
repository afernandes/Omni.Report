using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// The metadata-driven section renders an editor per <c>[PropertyGrid]</c> property (chosen by type),
/// plus an <c>fx</c> toggle for bindable ones — entirely from reflection, with no per-kind markup. So a
/// shape shows its fill/corner editors and a line its orientation editor automatically.
/// </summary>
public class PropertyGridMetaSectionTests : Bunit.BunitContext
{
    public PropertyGridMetaSectionTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Renders_metadata_editors_for_a_shape_with_fx_toggles()
    {
        var cut = Render<PropertyGridMetaSection>(p =>
            p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.Rectangle, "r1")));

        cut.Markup.Should().Contain("Shape", "descriptors are grouped under their category header");
        cut.Markup.Should().Contain("Fill");
        cut.Markup.Should().Contain("Corner radius");
        cut.Markup.Should().Contain(">fx<", "every bindable property gets an fx toggle");
    }

    [Fact]
    public void Renders_the_line_orientation_enum_editor_from_metadata()
    {
        var cut = Render<PropertyGridMetaSection>(p =>
            p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.Line, "l1")));

        cut.Markup.Should().Contain("Orientation");
        cut.Markup.Should().Contain("TopLeftToBottomRight", "the enum editor lists the LineDirection values");
    }

    [Fact]
    public void Border_dropdown_offers_every_style_including_DashDot()
    {
        var cut = Render<PropertyGridMetaSection>(p =>
            p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.TextBox, "t1") { Expression = "x" }));

        cut.Markup.Should().Contain("DashDot", "the border dropdown must offer every BorderLineStyle, not just 5 of 6");
    }

    [Fact]
    public void Editing_a_non_uniform_border_does_not_erase_it()
    {
        // Regression: a bottom-only border shows its visible Bottom side; editing the thickness used to
        // rebuild every side from Top (= None) and ERASE the border. The write now bases off the same
        // first-visible side it displays.
        var vm = new ElementViewModel(DesignerElementKind.TextBox, "t1") { Expression = "x" };
        var none = new BorderSide(BorderLineStyle.None, Unit.Zero, Color.Black);
        vm.Border = new Border(none, none, none, new BorderSide(BorderLineStyle.Solid, Unit.FromPoint(1), Color.Red));
        var cut = Render<PropertyGridMetaSection>(p => p.Add(x => x.Element, vm));

        cut.FindAll("input[type=number][max='10']").First().Change("2");

        var border = ((TextBoxElement)vm.ToElement()).Style.Border!;
        new[] { border.Top, border.Right, border.Bottom, border.Left }
            .Should().Contain(s => s.Style != BorderLineStyle.None, "editing the thickness must not erase the border");
    }

    [Fact]
    public void Selecting_custom_format_opens_the_input_without_persisting_a_bogus_format()
    {
        var vm = new ElementViewModel(DesignerElementKind.TextBox, "t1") { Expression = "x" };
        var cut = Render<PropertyGridMetaSection>(p => p.Add(x => x.Element, vm));

        cut.FindAll("select").First(s => s.TextContent.Contains("Custom")).Change("__custom__");

        ((TextBoxElement)vm.ToElement()).Style.Format.Should().NotBe("custom", "selecting Custom must not persist a bogus .NET format string");
        cut.FindAll("input[placeholder='e.g. #,##0.00']").Should().NotBeEmpty("the custom format input opens");
    }

    [Fact]
    public void Fx_button_requests_the_rich_expression_editor_for_the_property_path()
    {
        string? requestedPath = null;
        var cut = Render<PropertyGridMetaSection>(p => p
            .Add(x => x.Element, new ElementViewModel(DesignerElementKind.Rectangle, "r1"))
            .Add(x => x.OnEditExpression, EventCallback.Factory.Create<string>(this, path => requestedPath = path)));

        cut.FindAll("[data-property=FillColor] button").Single(b => b.TextContent.Trim() == "fx").Click();

        requestedPath.Should().Be("FillColor", "fx asks the host to open the Monaco editor for that property's binding");
    }

    [Fact]
    public void A_bound_property_previews_its_expression_with_a_clear_button()
    {
        var vm = new ElementViewModel(DesignerElementKind.Rectangle, "r1");
        vm.SetPropertyExpression("FillColor", "Fields.Cor");

        var cut = Render<PropertyGridMetaSection>(p => p.Add(x => x.Element, vm));

        cut.Markup.Should().Contain("Fields.Cor", "a bound property previews its expression instead of the static editor");
        cut.FindAll("button").Should().Contain(b => b.TextContent.Trim() == "×", "and offers a clear button to drop the binding");
    }

    [Fact]
    public void Text_element_renders_rich_appearance_editors_from_the_flattened_style()
    {
        var cut = Render<PropertyGridMetaSection>(p =>
            p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.TextBox, "t1")));

        cut.Markup.Should().Contain("Font", "the flattened Style.Font row");
        cut.Markup.Should().Contain("Text color", "the flattened Style.ForeColor row");
        cut.Markup.Should().Contain("Horizontal alignment");
        cut.Find("[data-property='Style.Font'] .font-summary").TextContent.Should().Contain("pt");
        cut.Find("[data-expand='Style.Font']").Click();
        cut.Find("[data-property='Style.Font.Style'] button[aria-label='Bold'] svg").Should().NotBeNull();
    }

    [Fact]
    public void Text_element_renders_border_and_padding_editors_from_metadata()
    {
        var cut = Render<PropertyGridMetaSection>(p =>
            p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.TextBox, "t1")));

        cut.Markup.Should().Contain("Border");
        cut.Markup.Should().Contain("Padding");
        cut.Markup.Should().Contain("Solid", "the border-style dropdown renders (not a generic editor)");
    }

    [Fact]
    public void Text_element_renders_the_format_preset_editor_from_metadata()
    {
        var cut = Render<PropertyGridMetaSection>(p =>
            p.Add(x => x.Element, new ElementViewModel(DesignerElementKind.TextBox, "t1")));

        cut.Markup.Should().Contain("Format");
        cut.Markup.Should().Contain("Currency", "the rich format preset dropdown renders (not a generic textbox)");
    }
}
