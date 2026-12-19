using FluentAssertions;
using Reporting.Bands;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class SequentialGroupPaginationTests
{
    private static TextBoxElement Text(string expression) => new()
    {
        Expression = expression,
        Bounds = new(0.Mm(), 0.Mm(), 120.Mm(), 6.Mm())
    };

    private static ReportDefinition Listing => ReportDefinition.Empty("Orders") with
    {
        Detail = new DetailBand(180.Mm(), new([Text("Item {Fields.Id}")]), DataSetName: "Orders", NoRowsMessage: "Empty"),
        DataSources = new([new DataSourceDefinition("Orders")]),
        Groups = new([new GroupBand("Order", "Fields.Id",
            Header: new ReportBand(BandKind.GroupHeader, 8.Mm(), new([Text("Start {Fields.Id}")])),
            Footer: new ReportBand(BandKind.GroupFooter, 8.Mm(), new([Text("End {Fields.Id} = {Sum(Fields.Id, 'Group')}")])))])
    };

    private static PaginationRequest Request(ReportDefinition definition, IReportDataSource source, params string[] fields)
    {
        var registry = new DataSourceRegistry();
        registry.Register(source);
        return new PaginationRequest { Definition = definition, DataSources = registry, OrderedGroupFields = fields };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StreamPagesAsync_PausedSource_ReleasesReaderOnCancellationOrBreak(bool cancel)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var source = new SequentialTestSource(1_000_000, pauseAfter: 2);
        var pages = new ReportPaginator().StreamPagesAsync(Request(Listing, source, "Id"), timeout.Token);
        await using (var reader = pages.GetAsyncEnumerator())
        {
            (await reader.MoveNextAsync()).Should().BeTrue();
            reader.Current.Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).Should().Contain("Item 1");
            reader.Current.Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).Should().Contain("End 1 = 1");
            if (cancel)
            {
                await timeout.CancelAsync();
                var next = () => reader.MoveNextAsync().AsTask();
                await next.Should().ThrowAsync<OperationCanceledException>();
            }
        }
        source.RowsRead.Should().Be(2);
        source.ReadCalls.Should().Be(1);
        source.Closed.Should().BeTrue();
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("mismatch")]
    [InlineData("history")]
    [InlineData("keep")]
    [InlineData("sort")]
    [InlineData("total")]
    public async Task StreamPagesAsync_UnsupportedPlan_ReadsSnapshotBeforeFirstPage(string scenario)
    {
        var group = Listing.Groups[0];
        var definition = scenario switch
        {
            "history" => Listing with { ReportHeader = new ReportBand(BandKind.ReportHeader, 8.Mm(), new([Text("{CountRows()}")])) },
            "keep" => Listing with { Groups = new([group with { KeepTogether = true }]) },
            "sort" => Listing with { Groups = new([group with { SortExpressions = new([new SortDescriptor("Fields.Id")]) }]) },
            "total" => Listing with { PageFooter = new ReportBand(BandKind.PageFooter, 8.Mm(), new([Text("{Page.Total}")])) },
            _ => Listing
        };
        string[] fields = scenario switch { "missing" => [], "mismatch" => ["Other"], _ => ["Id"] };
        var source = new SequentialTestSource(8);
        await using var reader = new ReportPaginator().StreamPagesAsync(Request(definition, source, fields)).GetAsyncEnumerator();
        (await reader.MoveNextAsync()).Should().BeTrue();
        source.RowsRead.Should().Be(8);
        source.Closed.Should().BeTrue();
    }

    [Fact]
    public async Task PaginateAsync_DecreasingKey_RejectsIncorrectOrder()
    {
        var source = Source(new[] { new { Id = 3 }, new { Id = 2 } });
        var action = () => new ReportPaginator().PaginateAsync(Request(Listing, source, "Id"));
        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*ascending group order*");
    }

    [Fact]
    public async Task PaginateAsync_HiddenFooter_DoesNotForceUnusedConversion()
    {
        var group = Listing.Groups[0];
        var definition = Listing with
        {
            Groups = new([group with { Footer = group.Footer! with { Visible = false } }])
        };
        var source = Source(new[] { new { Id = "A" }, new { Id = "B" } });
        var actual = await new ReportPaginator().PaginateAsync(Request(definition, source, "Id"));
        actual.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().Select(p => p.Text)
            .Should().Equal("Start A", "Item A", "Start B", "Item B");
    }

    [Fact]
    public async Task StreamPagesAsync_DecreasingInnerKeyAfterFirstPage_FailsWithoutRestart()
    {
        var definition = Listing with
        {
            Groups = new([new GroupBand("Store", "Fields.Store"), Listing.Groups[0]])
        };
        var source = Source(new[] { new { Store = 1, Id = 1 }, new { Store = 1, Id = 2 }, new { Store = 1, Id = 1 } });
        var pages = new ReportPaginator().StreamPagesAsync(Request(definition, source, "Store", "Id"));
        await using var reader = pages.GetAsyncEnumerator();
        (await reader.MoveNextAsync()).Should().BeTrue();
        var next = () => reader.MoveNextAsync().AsTask();
        await next.Should().ThrowAsync<InvalidOperationException>().WithMessage("*level 2*");
    }

    [Fact]
    public async Task PaginateAsync_EmptySource_ProducesEquivalentNoRowsMessage()
    {
        var paginator = new ReportPaginator();
        var expected = await paginator.PaginateAsync(Request(Listing, new SequentialTestSource(0)));
        var actual = await paginator.PaginateAsync(Request(Listing, new SequentialTestSource(0), "Id"));
        var message = actual.Pages.Single().Primitives.OfType<DrawTextPrimitive>().Single();
        var baseline = expected.Pages.Single().Primitives.OfType<DrawTextPrimitive>().Single();
        message.Text.Should().Be("Empty");
        // EmitNoRows creates a new synthetic label for each execution.
        message.Should().Be(baseline with { SourceElementId = message.SourceElementId });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public async Task PaginateAsync_NestedGroupsWithRepeatedHeaders_MatchesSnapshot(int count)
    {
        var rows = Enumerable.Range(1, count).Select(id => new
        {
            Id = id,
            Store = (id - 1) / 8,
            Product = ((id - 1) / 4) % 2,
            Amount = id % 3 == 0 ? (decimal?)null : id * 1.25m
        });
        var definition = Listing with
        {
            Groups = new([
                new GroupBand("Store", "Fields.Store",
                    Header: new ReportBand(BandKind.GroupHeader, 8.Mm(), new([Text("Store {Fields.Store}")])),
                    Footer: new ReportBand(BandKind.GroupFooter, 8.Mm(), new([Text("{Sum(Fields.Amount, 'Group'):F2}")])),
                    RepeatHeaderOnNewPage: true),
                new GroupBand("Product", "Fields.Product",
                    Header: new ReportBand(BandKind.GroupHeader, 8.Mm(), new([Text("Product {Fields.Product}")])),
                    Footer: new ReportBand(BandKind.GroupFooter, 8.Mm(), new([
                        Text("{Avg(Fields.Amount, 'Group'):F2}"), Text("{Count(Fields.Amount, 'Group')}"),
                        Text("{CountRows('Group')}"), Text("End {Fields.Id}")])),
                    RepeatHeaderOnNewPage: true)])
        };
        var paginator = new ReportPaginator();
        var expected = await paginator.PaginateAsync(Request(definition, Source(rows)));
        var actual = await paginator.PaginateAsync(Request(definition, Source(rows), "Store", "Product"));
        actual.Should().Be(expected);
    }

    private static IReportDataSource Source<T>(IEnumerable<T> rows) => new EnumerableDataSource<T>("Orders", rows);
}
