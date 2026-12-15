using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class LabelPageFlowTests
{
    [Fact]
    public async Task PaginateAsync_ExactFitLabels_ResetsGapAndClipOnColumnAndPageChanges()
    {
        var setup = new PageSetup(new PaperSize("Stock", new Unit(4200), new Unit(2500)),
            Margins: Thickness.Uniform(new Unit(100)), Columns: 2, ColumnSpacing: new Unit(200))
        {
            Labels = new LabelLayout(new Unit(1100), new Unit(100))
        };
        var definition = ReportDefinition.Empty("Labels") with
        {
            PageSetup = setup,
            Detail = new DetailBand(new Unit(1100), EquatableArray.Create<ReportElement>(new TextBoxElement
            {
                Id = "product",
                Bounds = new Rectangle(Unit.Zero, Unit.Zero, new Unit(1900), new Unit(250)),
                Expression = "Fields.Produto"
            }), DataSetName: "Vendas")
        };
        var request = TestData.BuildRequest(definition, TestData.ManyRows(5));
        var report = await new ReportPaginator().PaginateAsync(request);

        Assert.Equal(2, report.PageCount);
        Assert.Collection(report.Pages[0].Primitives,
            primitive => CheckLabel(primitive, "p0", 100, 100),
            primitive => CheckLabel(primitive, "p1", 100, 1300),
            primitive => CheckLabel(primitive, "p2", 2200, 100),
            primitive => CheckLabel(primitive, "p3", 2200, 1300));
        CheckLabel(Assert.Single(report.Pages[1].Primitives), "p4", 100, 100);
    }

    private static void CheckLabel(LayoutPrimitive primitive, string expected, int x, int y)
    {
        var text = Assert.IsType<DrawTextPrimitive>(primitive);
        Assert.Equal(expected, text.Text);
        Assert.Equal(new Rectangle(new(x), new(y), new(1900), new(1100)), text.ClipBounds);
        Assert.Equal(new Rectangle(new(x), new(y), new(1900), new(250)), text.Bounds);
    }
}
