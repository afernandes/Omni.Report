using Reporting.Bands;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class DetailVisibilityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PaginateAsync_ConditionallyHiddenDetail_UsesSpaceOnlyForVisibleRows(bool labels)
    {
        var report = ReportBuilder.Create("Packing list")
            .Page(page =>
            {
                page.Margins(10);
                if (labels) page.Columns(2).Labels(10, 2);
            })
            .DataSource("Items", new[]
            {
                new { Name = "First", Quantity = 2 },
                new { Name = "Middle", Quantity = 0 },
                new { Name = "Last", Quantity = 3 }
            })
            .DetailDataSet("Items")
            .Detail(band => band.Height(10).Band.Visible("Fields.Quantity > 0")
                .Text("{Fields.Name}").Bounds(0, 0, 35, 5))
            .ReportFooter(band => band.Height(6).Text("Records: {CountRows()}").Bounds(0, 0, 35, 5))
            .Build();

        var serializer = new RepxSerializer();
        var definition = serializer.LoadFromBytes(serializer.SaveToBytes(report.Definition));
        var rendered = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = definition,
            DataSources = report.DataSources
        });

        var texts = Assert.Single(rendered.Pages).Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(["First", "Last", "Records: 3"], texts.Select(text => text.Text));
        double distance = (texts[1].Bounds.Y - texts[0].Bounds.Y).ToMm();
        Assert.InRange(distance, labels ? 11.95 : 9.95, labels ? 12.05 : 10.05);
    }

    [Theory]
    [InlineData(false, "1 = 0")]
    [InlineData(true, "1 = 0")]
    public async Task PaginateAsync_AllDetailRowsHidden_SkipsDetailPageBreaks(bool visible, string condition)
    {
        var report = ReportBuilder.Create("Summary")
            .ReportHeader(band => band.Height(10).Label("Header").Bounds(0, 0, 35, 5))
            .Detail(band => band.Height(10).Band.Visible(condition).Label("Detail").Bounds(0, 0, 35, 5))
            .DetailPageBreak(PageBreak.StartAndEnd)
            .ReportFooter(band => band.Height(10).Label("Footer").Bounds(0, 0, 35, 5))
            .Build();

        var definition = report.Definition with { Detail = report.Definition.Detail with { Visible = visible } };
        var rendered = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = definition,
            DataSources = report.DataSources
        });
        var texts = Assert.Single(rendered.Pages).Primitives.OfType<DrawTextPrimitive>().Select(text => text.Text);
        Assert.Equal(["Header", "Footer"], texts);
    }
}
