using Reporting.Authoring;
using Reporting.Data;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Core.Tests.Authoring;

public sealed class BusinessStockTests
{
    private static readonly DataSourceDefinition Items = new("Items", Fields: new([new("Name", typeof(string))]));
    private static ReportBlueprint Plan => ReportBlueprint.Suggest("Items", ReportTemplate.Labels, PageSetup.A4Portrait, Items);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(320, 1)]
    [InlineData(30, -1)]
    public void RowsPerColumn_InvalidVerticalGeometry_RejectsUnprintableLabels(int height, int gap)
    {
        var stock = LabelStock.TwoBySeven with { Height = Unit.FromMm(height), RowGap = Unit.FromMm(gap) };
        var plan = Plan.WithLabels(stock);
        Assert.Equal(0, LabelStock.RowsPerColumn(plan.Page));
        Assert.Contains(plan.Validate([Items]), issue => issue.Code == "labels.invalid");
    }

    [Fact]
    public void RowsPerColumn_UnsupportedPageOrNoColumnWidth_ReturnsZero()
    {
        var stock = LabelStock.ThreeByEight;
        Assert.Equal(0, LabelStock.RowsPerColumn(PageSetup.A4Portrait));
        Assert.Equal(0, LabelStock.RowsPerColumn(stock.Apply(new PageSetup(PaperSize.Thermal58))));
        var plan = Plan.WithLabels(stock with { ColumnGap = Unit.FromMm(125) });
        Assert.Equal(0, LabelStock.RowsPerColumn(plan.Page));
        Assert.Contains(plan.Validate([Items]), issue => issue.Code == "page.invalid");
    }

    [Theory]
    [InlineData(57, 3)]
    [InlineData(58, -1)]
    [InlineData(58, 29)]
    [InlineData(80, double.NaN)]
    [InlineData(80, double.PositiveInfinity)]
    public void WithReceipt_UnsupportedRollOrInvalidMargin_RejectsBeforeBuilding(int width, double margin)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Plan.WithReceipt(width, margin));
    }

    [Fact]
    public void Validate_ReceiptWithLabelGridOrMultipleColumns_ReportsPaperConflict()
    {
        var receipt = Plan.WithReceipt(80);
        var grid = LabelStock.TwoBySeven.Apply(receipt.Page);
        foreach (var page in new[] { grid with { Columns = 1 }, receipt.Page with { Columns = 2 } })
        {
            var invalid = receipt with { Page = page };
            Assert.Contains(invalid.Validate([Items]), issue => issue.Code == "receipt.paper");
        }
    }

    [Fact]
    public void Validate_EmptyFontOrUnknownPresentation_RejectsIdentity()
    {
        foreach (var identity in new[] { new ReportIdentity(" "), new ReportIdentity(Presentation: (ReportPresentation)99) })
        {
            var plan = Plan.WithReceipt(58).WithIdentity(identity);
            Assert.Contains(plan.Validate([Items]), issue => issue.Code == "identity.font");
        }
    }
}
