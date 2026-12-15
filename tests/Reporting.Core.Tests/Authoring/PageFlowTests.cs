using Reporting.Authoring;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Core.Tests.Authoring;

public sealed class PageFlowTests
{
    private static readonly DataSourceDefinition Inventory = new(
        "Inventory", Fields: EquatableArray.Create(new DataField("Code", typeof(string))));

    [Fact]
    public void Build_LandscapeLabels_UsesOrientedWidthAndPreservesSorting()
    {
        var setup = PageSetup.A4Portrait with
        {
            Orientation = Orientation.Landscape,
            Columns = 3,
            ColumnSpacing = 5.Mm(),
            Labels = new LabelLayout(20.Mm(), 2.Mm())
        };
        var blueprint = new ReportBlueprint("Stock", ReportTemplate.Labels, setup,
            Inventory.Name, ["Code"], Sort: "Code", Descending: true);

        var report = blueprint.Build([Inventory]);

        var expectedWidth = (PaperSize.A4.Height.Mils - setup.Margins.Horizontal.Mils
            - 2 * setup.ColumnSpacing.Mils) / 3;
        Assert.Equal(expectedWidth, Assert.Single(report.Detail.Elements).Bounds.Width.Mils);
        Assert.Equal(20.Mm(), report.Detail.Height);
        Assert.Equal(new SortDescriptor("Fields.Code", SortDirection.Descending),
            Assert.Single(report.Detail.SortExpressions));
    }

    [Fact]
    public void Build_ColumnsConsumePrintableArea_RejectsLayout()
    {
        var setup = PageSetup.A4Portrait with { Columns = 2, ColumnSpacing = PaperSize.A4.Width };
        var blueprint = new ReportBlueprint("Stock", ReportTemplate.Blank, setup);

        Assert.Equal(Unit.Zero, setup.GetColumnWidth());
        Assert.Throws<ArgumentException>(() => blueprint.Build([]));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(220, 0)]
    [InlineData(20, -1)]
    public void Build_InvalidLabelStock_RejectsLayout(int height, int spacing)
    {
        var setup = PageSetup.A4Portrait with
        {
            Orientation = Orientation.Landscape,
            Labels = new LabelLayout(height.Mm(), spacing.Mm())
        };
        var blueprint = new ReportBlueprint("Stock", ReportTemplate.Labels, setup, Inventory.Name, ["Code"]);

        Assert.Throws<ArgumentException>(() => blueprint.Build([Inventory]));
    }

    [Theory]
    [InlineData(false, false, PageBreak.None)]
    [InlineData(true, false, PageBreak.Start)]
    [InlineData(false, true, PageBreak.End)]
    [InlineData(true, true, PageBreak.StartAndEnd)]
    public void EffectivePageBreak_GroupFlags_ResolvesFlowUnlessExplicitlyOverridden(
        bool before, bool after, PageBreak expected)
    {
        var group = new GroupBand("Stock", "Fields.Code", NewPageBefore: before, NewPageAfter: after);

        Assert.Equal(expected, group.EffectivePageBreak());
        Assert.Equal(PageBreak.End, (group with { PageBreak = PageBreak.End }).EffectivePageBreak());
    }
}
