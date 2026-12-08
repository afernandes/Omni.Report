using System.Data;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Reporting.CodeFirst;
using Reporting.DataSources.AdoNet;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.DataSources.Sqlite.Tests;

public sealed class SequentialSqlitePaginationTests
{
    [Fact]
    public async Task StreamPagesAsync_ConsumerStopsAfterFirstPage_ClosesConnectionBeforeReadingAllRows()
    {
        int evaluatedRows = 0;
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.CreateFunction<long, long>("observe", id =>
        {
            Interlocked.Increment(ref evaluatedRows);
            return id;
        });
        var source = new AdoNetDataSource("Orders", () => connection, new AdoNetQuery("""
            WITH RECURSIVE orders(id) AS (
                SELECT 1 UNION ALL SELECT id + 1 FROM orders WHERE id < 1000
            )
            SELECT observe(id) AS Id FROM orders
            """));
        var report = ReportBuilder.Create("Orders").Page(p => p.A4().Margins(15))
            .DataSource("Orders", source)
            .DetailDataSet("Orders")
            .Detail(d => d.Height(180).Text("{Fields.Id}").At(0, 0).Size(30, 6)).Build();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request, timeout.Token))
        {
            page.Primitives.OfType<DrawTextPrimitive>().Single().Text.Should().Be("1");
            break;
        }

        evaluatedRows.Should().BeInRange(2, 10);
        connection.State.Should().Be(ConnectionState.Closed);
        timeout.IsCancellationRequested.Should().BeFalse();
    }
}
