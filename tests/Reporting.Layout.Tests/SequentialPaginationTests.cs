using FluentAssertions;
using Reporting.Bands;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class SequentialPaginationTests
{
    private static readonly TextBoxElement Field = new()
    {
        Id = "order",
        Expression = "Order {Fields.Orders.Id}",
        Bounds = new(0.Mm(), 0.Mm(), 100.Mm(), 6.Mm())
    };

    private static ReportDefinition Listing => ReportDefinition.Empty("Orders") with
    {
        Detail = new DetailBand(180.Mm(), new([Field]), NoRowsMessage: "No orders", DataSetName: "Orders"),
        DataSources = new([new DataSourceDefinition("Orders")])
    };

    private static PaginationRequest Request(ReportDefinition definition, SequentialTestSource source,
        PaginationLimits? limits = null)
    {
        var registry = new DataSourceRegistry();
        registry.Register(source);
        return new PaginationRequest { Definition = definition, DataSources = registry, Limits = limits };
    }

    [Fact]
    public async Task StreamPagesAsync_SourcePausedAfterTwoRows_YieldsFirstPageAndClosesReaderOnExit()
    {
        var definition = Listing with
        {
            Detail = Listing.Detail with { Elements = new([Field with { Expression = "{Concat('Order ', Fields.Orders.Id)}" }]) }
        };
        var source = new SequentialTestSource(100, pauseAfter: 2);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await foreach (var page in new ReportPaginator().StreamPagesAsync(Request(definition, source), timeout.Token))
        {
            page.Primitives.OfType<DrawTextPrimitive>().Single().Text.Should().Be("Order 1");
            break;
        }

        timeout.IsCancellationRequested.Should().BeFalse();
        source.ReadCalls.Should().Be(1);
        source.RowsRead.Should().Be(2);
        source.Closed.Should().BeTrue();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public async Task PrepareAsync_SequentialListing_MatchesOrderedSnapshot(int count)
    {
        var definition = Listing;
        var ordered = definition with
        {
            Detail = definition.Detail with { SortExpressions = new([new SortDescriptor("Fields.Id")]) }
        };
        var paginator = new ReportPaginator();
        var expected = await paginator.PaginateAsync(Request(ordered, new(count)));
        var source = new SequentialTestSource(count);
        using var prepared = await paginator.PrepareAsync(Request(definition, source));

        prepared.ToRenderedReport().Should().Be(expected);
        source.ReadCalls.Should().Be(1);
        source.Closed.Should().BeTrue();
    }

    [Fact]
    public async Task PrepareAsync_EmptySource_EmitsNoRowsMessageAndClosesSource()
    {
        var source = new SequentialTestSource(0);
        using var prepared = await new ReportPaginator().PrepareAsync(Request(Listing, source));

        prepared.PageCount.Should().Be(1);
        prepared.GetPage(0).Primitives.OfType<DrawTextPrimitive>().Single().Text.Should().Be("No orders");
        source.ReadCalls.Should().Be(1);
        source.Closed.Should().BeTrue();
    }

    [Theory]
    [InlineData("CountRows()", "8")]
    [InlineData("'Total: {CountRows()}'", "'Total: 8'")]
    public async Task StreamPagesAsync_ReportAggregateInHeader_ReadsSnapshotBeforeFirstPage(string expression, string expected)
    {
        var definition = Listing with
        {
            ReportHeader = new ReportBand(BandKind.ReportHeader, 8.Mm(),
                new([Field with { Id = "count", Expression = expression }]))
        };
        var source = new SequentialTestSource(8);
        await foreach (var page in new ReportPaginator().StreamPagesAsync(Request(definition, source)))
        {
            source.RowsRead.Should().Be(8);
            source.Closed.Should().BeTrue();
            page.Primitives.OfType<DrawTextPrimitive>().First().Text.Should().Be(expected);
            break;
        }
    }

    [Fact]
    public async Task PrepareAsync_SequentialSourceExceedsBudget_ClosesSourceAndRemovesPartialFile()
    {
        var source = new SequentialTestSource(100);
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var request = Request(Listing, source, new PaginationLimits { MaxSourceRows = 3 });
            var action = () => new ReportPaginator().PrepareAsync(request, new() { TemporaryDirectory = directory.FullName });
            await action.Should().ThrowAsync<PaginationLimitExceededException>();
            source.RowsRead.Should().Be(4);
            source.Closed.Should().BeTrue();
            directory.EnumerateFiles().Should().BeEmpty();
        }
        finally
        {
            directory.Delete();
        }
    }
}
