using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class WatermarkAuthoringTests
{
    [Fact]
    public async Task Build_Invoice_MatchesDirectAndFluentCanvas()
    {
        var invoice = Sample26_WatermarkedInvoice.Build();
        var authored = Assert.Single((await invoice.PaginateAsync()).Pages);
        using var measure = new SkiaRenderingContext();
        using var direct = new RecordingRenderingContext(measure);
        using var fluent = new RecordingRenderingContext(measure);
        Sample26_WatermarkedInvoice.Draw(direct);
        Sample26_WatermarkedInvoice.DrawFluent(fluent);
        var recorded = Assert.Single(direct.Pages);
        Assert.Equal(recorded, Assert.Single(fluent.Pages));
        Assert.Equal(recorded.PageSetup, authored.PageSetup);
        var expected = recorded.Primitives.OfType<DrawTextPrimitive>().ToArray();
        var actual = authored.Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(expected.Select(t => t.Text), actual.Select(t => t.Text));
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.InRange(Math.Abs(expected[i].Bounds.X.Mils - actual[i].Bounds.X.Mils), 0, 1);
            Assert.InRange(Math.Abs(expected[i].Bounds.Y.Mils - actual[i].Bounds.Y.Mils), 0, 1);
        }
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = invoice.Definition, DataSources = invoice.DataSources
        });
        Assert.Equal(authored, prepared.GetPage(0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task PaginateAsync_TallAndWideMatrix_MarksEachPhysicalPageWithoutMovingContent(int columns)
    {
        var rows = Enumerable.Range(1, 35).SelectMany(row => Enumerable.Range(1, 12)
            .Select(column => new { Store = $"Store {row:D2}", Period = $"P{column:D2}", Sales = row * column })).ToArray();
        Report Build(PageWatermark? mark) => ReportBuilder.Create("Sales")
            .Page(page => page.CustomPaper("Matrix", 120, 90).Margins(5).Columns(columns).Watermark(mark))
            .DataSource("Sales", rows)
            .ReportHeader(band => band.Height(10).Tablix(matrix => matrix.DataSet("Sales")
                .RowGroup("Fields.Store").ColumnGroup("Fields.Period").Cell("Fields.Sales").MinColumnWidth(20))
                .At(0, 0).Size(100, 70))
            .Detail(band => band.Height(0)).Build();

        var marked = Build(Sample26_WatermarkedInvoice.Watermark);
        var original = marked.Definition with { PageSetup = marked.Definition.PageSetup with { Watermark = null } };
        var expected = await new Report(original, marked.DataSources).PaginateAsync();
        var actual = await marked.PaginateAsync();
        Assert.True(expected.PageCount > 2);
        Assert.Equal(expected.PageCount, actual.PageCount);
        for (int index = 0; index < actual.PageCount; index++)
        {
            Assert.Equal(expected.Pages[index].Primitives, actual.Pages[index].Primitives);
            Assert.Equal(Sample26_WatermarkedInvoice.Watermark, actual.Pages[index].PageSetup.Watermark);
        }
    }
}
