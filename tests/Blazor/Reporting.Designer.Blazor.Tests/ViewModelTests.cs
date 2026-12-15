using FluentAssertions;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public class ViewModelTests
{
    [Fact]
    public void Element_kind_round_trips_through_to_from_element()
    {
        var vm = new ElementViewModel(DesignerElementKind.TextBox, "abc")
        {
            Expression = "{Fields.Total:C}",
            X = Unit.FromMm(10),
            Y = Unit.FromMm(20),
            Width = Unit.FromMm(80),
            Height = Unit.FromMm(6),
            FontSize = 12,
            IsBold = true,
        };
        var element = vm.ToElement();
        var back = ElementViewModel.FromElement(element);
        back.Kind.Should().Be(DesignerElementKind.TextBox);
        back.Expression.Should().Be("{Fields.Total:C}");
        back.FontSize.Should().Be(12);
        back.IsBold.Should().BeTrue();
        back.X.Should().Be(vm.X);
    }

    [Theory]
    [InlineData(DesignerElementKind.Label)]
    [InlineData(DesignerElementKind.TextBox)]
    [InlineData(DesignerElementKind.Line)]
    [InlineData(DesignerElementKind.Rectangle)]
    [InlineData(DesignerElementKind.Ellipse)]
    [InlineData(DesignerElementKind.Image)]
    [InlineData(DesignerElementKind.Barcode)]
    public void Every_element_kind_materializes_an_element(DesignerElementKind kind)
    {
        var vm = new ElementViewModel(kind, "id");
        var element = vm.ToElement();
        element.Should().NotBeNull();
        element.Id.Should().Be("id");
    }

    [Fact]
    public void Definition_view_model_builds_definition_with_seeded_bands()
    {
        var vm = new ReportDefinitionViewModel("Test");
        vm.Bands.Should().HaveCount(3);
        vm.FindBand(DesignerBandKind.Detail).Should().NotBeNull();
        var def = vm.Build();
        def.Name.Should().Be("Test");
        def.PageHeader.Should().NotBeNull();
        def.PageFooter.Should().NotBeNull();
    }

    [Fact]
    public void Designer_state_round_trip_via_repx()
    {
        var state = new DesignerState();
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        detail.AddElement(new ElementViewModel(DesignerElementKind.Label, "lbl1")
        {
            Text = "Hello",
            X = Unit.FromMm(10),
            Y = Unit.FromMm(1),
            Width = Unit.FromMm(50),
            Height = Unit.FromMm(6),
        });
        var bytes = state.Save();
        bytes.Should().NotBeEmpty();
        state.IsDirty.Should().BeFalse();

        var reloaded = new DesignerState();
        reloaded.Load(bytes);
        var reloadedDetail = reloaded.Report.FindBand(DesignerBandKind.Detail)!;
        reloadedDetail.Elements.Should().ContainSingle();
        reloadedDetail.Elements[0].Text.Should().Be("Hello");
    }

    [Fact]
    public void Designer_state_marks_dirty_on_element_change()
    {
        var state = new DesignerState();
        state.IsDirty.Should().BeFalse();
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        detail.AddElement(new ElementViewModel(DesignerElementKind.TextBox, "x"));
        state.IsDirty.Should().BeTrue();
    }

    [Fact]
    public void Selection_change_clears_previous_selection()
    {
        var state = new DesignerState();
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        var a = new ElementViewModel(DesignerElementKind.Label, "a") { Text = "A" };
        var b = new ElementViewModel(DesignerElementKind.Label, "b") { Text = "B" };
        detail.AddElement(a);
        detail.AddElement(b);

        state.SelectedElement = a;
        a.IsSelected.Should().BeTrue();
        state.SelectedElement = b;
        a.IsSelected.Should().BeFalse();
        b.IsSelected.Should().BeTrue();
        state.SelectedElement = null;
        b.IsSelected.Should().BeFalse();
    }
}
