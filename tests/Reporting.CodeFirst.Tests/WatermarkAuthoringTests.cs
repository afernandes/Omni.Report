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
            Definition = invoice.Definition,
            DataSources = invoice.DataSources
        });
        Assert.Equal(authored, prepared.GetPage(0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RecordCopies_DraftParameter_MatchesCodeFirstOnEveryPhysicalPage(bool isDraft)
    {
        using var measure = new SkiaRenderingContext();
        var canvas = Sample26_WatermarkedInvoice.RecordCopies(measure, isDraft);
        var report = await Sample26_WatermarkedInvoice.BuildCopies(isDraft).PaginateAsync();
        string? draft = isDraft ? "DRAFT" : null;
        Assert.Equal(new[] { null, null, draft, draft, "END OF INVOICE" },
            report.Pages.Select(page => page.PageSetup.Watermark?.Text?.Value));
        Assert.NotNull(report.Pages[0].PageSetup.Watermark!.Image);
        Assert.Null(report.Pages[1].PageSetup.Watermark);
        Assert.Equal(report.PageCount, canvas.PageCount);
        for (int i = 0; i < report.PageCount; i++)
        {
            var expected = report.Pages[i];
            var actual = canvas.Pages[i];
            Assert.Equal(expected.PageSetup, actual.PageSetup);
            var labels = expected.Primitives.OfType<DrawTextPrimitive>().ToArray();
            var draws = actual.Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(labels.Select(t => t.Text), draws.Select(t => t.Text));
            for (int j = 0; j < labels.Length; j++)
            {
                Assert.Equal(labels[j].Bounds, draws[j].Bounds);
                Assert.Equal(labels[j].Style, draws[j].Style);
            }
        }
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
            .Parameters(parameters => parameters.Add("IsDraft", defaultValue: true))
            .DataSource("Sales", rows)
            .ReportHeader(band => band.Height(10).Tablix(matrix => matrix.DataSet("Sales")
                .RowGroup("Fields.Store").ColumnGroup("Fields.Period").Cell("Fields.Sales").MinColumnWidth(20))
                .At(0, 0).Size(100, 70))
            .Detail(band => band.Height(0)).Build();

        var marked = Build(Sample26_WatermarkedInvoice.Watermark);
        var policy = Sample26_WatermarkedInvoice.BuildCopies().Definition.Watermarks;
        var original = marked.Definition with { PageSetup = marked.Definition.PageSetup with { Watermark = null } };
        var expected = await new Report(original, marked.DataSources).PaginateAsync();
        var actual = await marked.PaginateAsync();
        var dynamicPages = await new Report(original with { Watermarks = policy }, marked.DataSources).PaginateAsync();
        Assert.True(expected.PageCount > 2);
        Assert.Equal(expected.Pages.Select(p => p.Primitives), dynamicPages.Pages.Select(p => p.Primitives));
        Assert.NotNull(dynamicPages.Pages[0].PageSetup.Watermark!.Image);
        Assert.Null(dynamicPages.Pages[1].PageSetup.Watermark);
        Assert.Equal("END OF INVOICE", dynamicPages.Pages[^1].PageSetup.Watermark!.Text!.Value);
        Assert.Equal(expected.PageCount, actual.PageCount);
        for (int index = 0; index < actual.PageCount; index++)
        {
            Assert.Equal(expected.Pages[index].Primitives, actual.Pages[index].Primitives);
            Assert.Equal(Sample26_WatermarkedInvoice.Watermark, actual.Pages[index].PageSetup.Watermark);
        }
    }
}
