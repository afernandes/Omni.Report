using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class BandAppearanceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PaginateAsync_ReopenedBandBindings_PaintEachVisibleOccurrence(bool json)
    {
        var report = ReportBuilder.Create("Stock")
            .DataSource("Items", new[] { new { Quantity = 1 }, new { Quantity = 0 }, new { Quantity = 2 } })
            .DetailDataSet("Items")
            .Detail(b => b.Height(8)
                .Band.Visible(false).Band.Visible("Fields.Quantity > 0")
                .Band.BackgroundColor("IIF(Fields.Quantity = 2, '#DDEEFF', '#FFFFFF')")
                .Text("{Fields.Quantity}").Bounds(0, 0, 12, 5)
                .Visible(false).Visible("Fields.Quantity > 0").BackgroundColor(Color.Red))
            .Build();
        IReportSerializer format = json ? new RepJsonSerializer() : new RepxSerializer();
        var definition = format.LoadFromBytes(format.SaveToBytes(report.Definition));
        var rendered = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = definition,
            DataSources = report.DataSources,
        });
        var primitives = Assert.Single(rendered.Pages).Primitives;
        Assert.Equal(["1", "2"], primitives.OfType<DrawTextPrimitive>().Select(p => p.Text));
        var fills = primitives.OfType<DrawRectanglePrimitive>().Where(p => p.IsBackground).ToArray();
        Assert.Equal([Color.White, Color.Red, Color.FromHex("#DDEEFF"), Color.Red], fills.Select(p => p.Fill!.Color));
        Assert.Equal(definition.PageSetup.ContentWidth, fills[0].Bounds.Width);
        Assert.Equal(fills[0].Bounds.Bottom, fills[2].Bounds.Y);
    }

    [Fact]
    public async Task PaginateAsync_SplitBand_PaintsEachFragmentInsideTheMargins()
    {
        var report = ReportBuilder.Create("Split")
            .Detail(b => b.Band.BackgroundColor(Color.Blue)
                .Label("First").Bounds(0, 0, 30, 8)
                .Label("Last").Bounds(0, 310, 30, 8))
            .Build();
        var rendered = await report.PaginateAsync();
        Assert.True(rendered.PageCount > 1);
        foreach (var page in rendered.Pages.Where(p => p.Primitives.OfType<DrawTextPrimitive>().Any()))
        {
            var fill = Assert.Single(page.Primitives.OfType<DrawRectanglePrimitive>(), p => p.IsBackground);
            Assert.Equal(Color.Blue, fill.Fill!.Color);
            Assert.Equal(page.PageSetup.ContentWidth, fill.Bounds.Width);
            Assert.True(fill.Bounds.Y >= page.PageSetup.Margins.Top);
            Assert.True(fill.Bounds.Bottom <= page.PageSetup.PageHeight - page.PageSetup.Margins.Bottom);
        }
    }
}
