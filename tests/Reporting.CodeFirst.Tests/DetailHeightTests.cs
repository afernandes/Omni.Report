using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class DetailHeightTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task PaginateAsync_ReopenedHeightBinding_PageBreakUsesMeasuredContent(bool json, bool growText)
    {
        var report = ReportBuilder.Create("Dispatch")
            .Page(page => page.CustomPaper("Dispatch", 100, 70).Margins(5))
            .DataSource("Items", new[]
            {
                new { Item = "First", Height = 24, Note = "OK" },
                new { Item = "Second", Height = 20, Note = "OK" },
                new { Item = "Last", Height = 12, Note = "Keep these items together. Check the printed quantity and the delivery date. Include all items in this shipment." }
            })
            .DetailDataSet("Items")
            .Detail(band => band.Height(4).Height("Fields.Height").Band.BackgroundColor(Color.Blue)
                .Text("{Fields.Item}").Bounds(0, 0, 20, 5)
                .Text("{Fields.Note}").Bounds(30, 0, 25, 5).ElementCanGrow(growText))
            .Build();
        IReportSerializer serializer = json ? new RepJsonSerializer() : new RepxSerializer();
        var definition = serializer.LoadFromBytes(serializer.SaveToBytes(report.Definition));
        Assert.Equal(Unit.FromMm(4), definition.Detail.Height);
        var rendered = await new Report(definition, report.DataSources).PaginateAsync();

        Assert.Equal(growText ? 2 : 1, rendered.PageCount);
        var firstPage = rendered.Pages[0].Primitives;
        var firstRows = firstPage.OfType<DrawRectanglePrimitive>().Where(fill => fill.IsBackground).ToArray();
        Assert.Equal(Unit.FromMm(24), firstRows[0].Bounds.Height);
        Assert.Equal(Unit.FromMm(20), firstRows[1].Bounds.Height);
        var lastPage = rendered.Pages[^1].Primitives;
        var lastRow = lastPage.OfType<DrawRectanglePrimitive>().Last(fill => fill.IsBackground);
        Assert.Contains(lastPage.OfType<DrawTextPrimitive>(), text => text.Text == "Last");
        if (growText)
        {
            Assert.DoesNotContain(firstPage.OfType<DrawTextPrimitive>(), text => text.Text == "Last");
            Assert.Equal(definition.PageSetup.Margins.Top, lastRow.Bounds.Y);
            Assert.True(lastRow.Bounds.Height > Unit.FromMm(16));
        }
        else
        {
            Assert.Equal(firstRows[1].Bounds.Bottom, lastRow.Bounds.Y);
            Assert.Equal(Unit.FromMm(12), lastRow.Bounds.Height);
        }
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 5)]
    public async Task PaginateAsync_ShrinkableDetailWithHeightBinding_RespectsBandFlag(bool shrink, int expectedHeight)
    {
        var report = ReportBuilder.Create("Dispatch")
            .Detail(band => band.Height("20").CanShrink(shrink).Band.BackgroundColor(Color.Blue)
                .Label("Item").Bounds(0, 0, 10, 5))
            .Build();
        var page = Assert.Single((await report.PaginateAsync()).Pages);
        var fill = Assert.Single(page.Primitives.OfType<DrawRectanglePrimitive>(), rect => rect.IsBackground);
        Assert.Equal(Unit.FromMm(expectedHeight), fill.Bounds.Height);
    }

    [Theory]
    [InlineData("-0.001")]
    [InlineData("'12'")]
    [InlineData("100000000000")]
    [InlineData("TotalPages()")]
    [InlineData("[Page.Total]")]
    [InlineData("Variables.DeferredHeight")]
    public async Task PaginateAsync_InvalidOrPageDependentHeight_IdentifiesProperty(string formula)
    {
        var report = ReportBuilder.Create("Dispatch")
            .Variable("DeferredHeight", "Page.Total", Reporting.Parameters.VariableScope.Row)
            .Detail(band => band.Height(formula).Label("Item").Bounds(0, 0, 10, 5))
            .Build();
        var error = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => report.PaginateAsync());
        Assert.Contains("Detail.Height", error.Message);
    }

    [Fact]
    public async Task PaginateAsync_LabelSheetWithHeightBinding_PreservesPhysicalPitch()
    {
        var report = ReportBuilder.Create("Labels")
            .Page(page => page.Labels(10, 2))
            .DataSource("Items", new[] { new { Id = 1 }, new { Id = 2 } })
            .DetailDataSet("Items")
            .Detail(band => band.Height(6).Height("TotalPages()").Text("{Fields.Id}").Bounds(0, 0, 10, 5))
            .Build();
        var page = Assert.Single((await report.PaginateAsync()).Pages);
        var rows = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(["1", "2"], rows.Select(row => row.Text));
        Assert.Equal(Unit.FromMm(10) + Unit.FromMm(2), rows[1].Bounds.Y - rows[0].Bounds.Y);
    }

    [Fact]
    public void Height_LiteralFollowingBinding_RestoresFixedHeight()
    {
        var detail = ReportBuilder.Create("Dispatch").Detail(band => band.Height("12").Height(7)).Build().Definition.Detail;
        Assert.False(detail.PropertyExpressions.ContainsKey(nameof(detail.Height)));
        Assert.Equal(Unit.FromMm(7), detail.Height);
    }

    [Fact]
    public async Task PaginateAsync_VisibleDetailWithReservedFooter_EvaluatesHeightOncePerOccurrence()
    {
        var report = ReportBuilder.Create("Dispatch")
            .Page(page => page.CustomPaper("Ticket", 80, 60).Margins(5))
            .DataSource("Items", new[] { new { Id = 0 }, new { Id = 1 }, new { Id = 2 } })
            .DetailDataSet("Items")
            .Detail(band => band.Height("Code.RowHeight(Fields.Id)").Band.Visible("Fields.Id > 0")
                .Text("{Fields.Id}").Bounds(0, 0, 20, 4))
            .PageFooter(band => band.Height(10).Label("Footer").Bounds(0, 0, 20, 5))
            .Build();
        var calls = new List<int>();
        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            CodeFunctionResolver = (_, args) =>
            {
                calls.Add(Convert.ToInt32(args[0]));
                return Unit.FromMm(22);
            }
        };
        var pages = (await new ReportPaginator().PaginateAsync(request)).Pages;
        Assert.Equal([1, 2], calls);
        Assert.Equal(2, pages.Count);
        for (int index = 0; index < pages.Count; index++)
        {
            var texts = pages[index].Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal([(index + 1).ToString(), "Footer"], texts.Select(text => text.Text));
            Assert.True(texts[0].Bounds.Bottom < texts[1].Bounds.Y);
        }
    }
}
