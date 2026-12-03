using Bunit;
using FluentAssertions;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// The Tablix pagination properties (<c>MinColumnWidth</c> / <c>RepeatColumnHeaders</c> / <c>KeepTogether</c>)
/// surface in the metadata-driven "Paginação" section of the PropertyGrid (via their <c>[PropertyGrid]</c>
/// annotations) and round-trip through the opaque Tablix model.
/// </summary>
public class TablixPaginationPropertyGridTests : Bunit.BunitContext
{
    public TablixPaginationPropertyGridTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Pagination_props_render_in_the_meta_section_for_a_tablix()
    {
        var vm = new ElementViewModel(DesignerElementKind.Tablix, "t1");

        var cut = Render<PropertyGrid>(p => p.Add(x => x.Element, vm));

        cut.Markup.Should().Contain("Paginação", "the metadata category header");
        cut.Markup.Should().Contain("Largura mín. de coluna", "the MinColumnWidth editor row");
        cut.Markup.Should().Contain("Repetir cabeçalho de coluna", "the RepeatColumnHeaders editor row");
        cut.Markup.Should().Contain("Manter junto", "the KeepTogether editor row");
    }

    [Fact]
    public void PropertyGrid_EditingCompoundHeader_PreservesCellGeometryAndOtherRows()
    {
        var header = new LabelElement { Text = "Order" };
        var first = new TablixCell(0, 0, header, RowSpan: 2);
        var second = new TablixCell(2, 0, new TextBoxElement { Expression = "Fields.Code" });
        var vm = ElementViewModel.FromElement(new TablixElement { HeaderRowCount = 2, Cells = new([first, second]) });
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, vm));
        grid.Find("input[value='Order']").Change("Purchase");
        grid.FindAll("button").Single(b => b.TextContent.Trim() == "Apply cell").Click();
        var result = (TablixElement)vm.ToElement();
        result.HeaderRowCount.Should().Be(2);
        result.Cells.Should().Equal(first with { Content = header with { Text = "Purchase" } }, second);
    }

    [Fact]
    public void FlatTableRowEditor_AppendingAHeaderAndMergingDown_PreservesTheDetailAnchor()
    {
        var header = new TablixCell(0, 0, new LabelElement { Text = "Order" });
        var detail = new TablixCell(1, 0, new TextBoxElement { Expression = "Fields.Code" });
        var vm = ElementViewModel.FromElement(new TablixElement { Cells = new([header, detail]) });
        var editor = Render<FlatTableRowEditor>(p => p.Add(x => x.Element, vm));
        editor.FindAll("button").Single(b => b.TextContent == "Add header row").Click();
        editor.Find("input[aria-label='Template row']").Change("1");
        editor.FindAll("label").Single(l => l.TextContent.Trim() == "Row span").QuerySelector("input")!.Change("2");
        editor.FindAll("button").Single(b => b.TextContent == "Apply cell").Click();
        ((TablixElement)vm.ToElement()).Cells.Should().Equal(header with { RowSpan = 2 }, detail with { RowIndex = 2 });
        editor.Find("input[aria-label='Template row']").Change("2");
        editor.FindAll("button").Single(b => b.TextContent == "Apply cell").Click();
        editor.Find("[role='alert']").TextContent.Should().Contain("unoccupied");
        ((TablixElement)vm.ToElement()).Cells.Should().HaveCount(2);
    }

    [Fact]
    public void TablixCellExpr_TwoMeasureMatrix_PreservesTitlesStylesAndIds()
    {
        var body = new TextBoxElement
        {
            Expression = "Sum(Fields.Amount)",
            Style = Reporting.Styling.Style.Default with { Format = "C2" },
        };
        var first = new TablixCell(1, 1, body) { MeasureTitle = "Revenue" };
        var second = new TablixCell(1, 2, new TextBoxElement { Expression = "Count(Fields.Id)" }) { MeasureTitle = "Sales" };
        var vm = ElementViewModel.FromElement(new TablixElement { Cells = new([first, second]) });
        vm.TablixCellExpr = "Sum(Fields.NetAmount)";
        var current = (TablixElement)vm.ToElement();
        current.Cells.Should().Equal(first with { Content = body with { Expression = "Sum(Fields.NetAmount)" } }, second);
    }

    [Fact]
    public void Setting_MinColumnWidth_via_the_meta_section_round_trips_to_the_model()
    {
        var vm = new ElementViewModel(DesignerElementKind.Tablix, "t1");
        var descriptor = PropertyGridDescriptors.For(typeof(TablixElement))
            .First(d => d.Name == nameof(TablixElement.MinColumnWidth));

        vm.ApplyMetaSet(descriptor, Unit.FromMm(25));

        ((TablixElement)vm.ToElement()).MinColumnWidth
            .Should().Be(Unit.FromMm(25), "the metadata edit persists onto the opaque Tablix model");
    }
}
