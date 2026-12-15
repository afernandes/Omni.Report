using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class PaginationSessionContractTests
{
    [Fact]
    public async Task PaginateAsync_RepeatedGroupWithPageCount_PreservesPositionedOutputAcrossDeliveryModes()
    {
        var paginator = new ReportPaginator();
        var request = CreateRequest();
        var report = await paginator.PaginateAsync(request);

        Assert.Equal(2, report.PageCount);
        Assert.Collection(report.Pages[0].Primitives,
            item => CheckText(item, "group-header", "c0", 787, 787, 3937, 394),
            item => CheckText(item, "product", "p0", 787, 1181, 3937, 236),
            item => CheckText(item, "pages", "2", 4724, 1181, 1181, 236),
            item => CheckText(item, "product", "p1", 787, 5905, 3937, 236),
            item => CheckText(item, "pages", "2", 4724, 5905, 1181, 236));
        Assert.Collection(report.Pages[1].Primitives,
            item => CheckText(item, "group-header", "c0", 787, 787, 3937, 394),
            item => CheckText(item, "product", "p2", 787, 1181, 3937, 236),
            item => CheckText(item, "pages", "2", 4724, 1181, 1181, 236),
            item => CheckText(item, "group-footer", "6", 787, 5905, 3937, 315));

        using var prepared = await paginator.PrepareAsync(request);
        Assert.Equal(report.PageCount, prepared.PageCount);
        for (int index = prepared.PageCount - 1; index >= 0; index--)
        {
            Assert.Equal(index + 1, report.Pages[index].PageNumber);
            Assert.Equal(report.Pages[index], prepared.GetPage(index));
        }

        int emitted = 0;
        await foreach (var page in paginator.StreamPagesAsync(request))
        {
            Assert.Equal(report.Pages[emitted++], page);
        }
        Assert.Equal(report.PageCount, emitted);
    }

    [Fact]
    public async Task PaginateAsync_AfterLimitCancellationAndExpressionTest_StartsWithFreshState()
    {
        var paginator = new ReportPaginator();
        var request = CreateRequest();
        var reference = await paginator.PaginateAsync(request);
        var restricted = new PaginationRequest
        {
            Definition = request.Definition,
            DataSources = request.DataSources,
            Limits = new PaginationLimits { MaxPages = 1 }
        };
        await Assert.ThrowsAsync<PaginationLimitExceededException>(() => paginator.PrepareAsync(restricted));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => paginator.PaginateAsync(request, cancellation.Token));
        var test = await paginator.TestExpressionAsync(request, "product", "Fields.Produto", recordIndex: 2);
        Assert.Equal("p2", test.Value);
        var next = await paginator.PaginateAsync(request);
        Assert.Equal(reference.Pages, next.Pages);
    }

    private static void CheckText(LayoutPrimitive item, string id, string value, int x, int y, int width, int height)
    {
        var text = Assert.IsType<DrawTextPrimitive>(item);
        Assert.Equal(id, text.SourceElementId);
        Assert.Equal(value, text.Text);
        Assert.Equal(new Rectangle(new(x), new(y), new(width), new(height)), text.Bounds);
    }

    private static PaginationRequest CreateRequest()
    {
        var definition = TestData.GroupedReport(120);
        definition = definition with
        {
            Groups = EquatableArray.Create(definition.Groups[0] with { RepeatHeaderOnNewPage = true }),
            Detail = definition.Detail with
            {
                Elements = EquatableArray.Create<ReportElement>(new TextBoxElement
                {
                    Id = "product",
                    Bounds = new(0.Mm(), 0.Mm(), 100.Mm(), 6.Mm()),
                    Expression = "Fields.Produto"
                }, new TextBoxElement
                {
                    Id = "pages",
                    Bounds = new(100.Mm(), 0.Mm(), 30.Mm(), 6.Mm()),
                    Expression = "Page.Total"
                })
            }
        };
        return TestData.BuildRequest(definition, TestData.ManyRows(3));
    }
}
