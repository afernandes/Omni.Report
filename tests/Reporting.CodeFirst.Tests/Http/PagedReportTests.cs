using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.WebService;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests.Http;

public sealed class PagedReportTests
{
    [Fact]
    public async Task StreamPagesAsync_ReopenedReport_CombinesGroupsAcrossAuthorizedLinks()
    {
        using var server = new LoopbackService();
        int calls = 0;
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true,
            authentication: _ => ValueTask.FromResult<AuthenticationHeaderValue?>(new("Bearer", $"session{++calls}")));
        var entry = HttpResource.CreatePaged("orders", "Orders", _ => true, endpoint, "orders", "items",
            HttpPagination.ByNextLink("next", "page"), new HttpSourceArgument("Region", typeof(string), HttpArgumentLocation.Query));
        var binding = entry.Bind() with { Arguments = new(new Dictionary<string, string> { ["Region"] = "Region" }) };
        var catalog = new SourceCatalog([entry]);
        var report = ReportBuilder.Create("Orders")
            .UseSourceCatalog(catalog)
            .Parameters(p => p.Add<string>("Region"))
            .DataSource("Orders", binding, new DataField("Store", typeof(int)), new DataField("Amount", typeof(decimal)))
            .DetailDataSet("Orders")
            .Group("Store", "Fields.Store", g => g
                .Detail(d => d.Height(180).Text("Sale {Fields.Amount}").At(0, 0).Size(90, 6))
                .Footer(f => f.Height(8).Text("Total {Sum(Fields.Amount, 'Group')}").At(0, 0).Size(90, 6)))
            .Build();
        var serializer = new OmniJsonSerializer();
        var bytes = serializer.SaveToBytes(report.Definition);
        Assert.DoesNotContain("127.0.0.1", Encoding.UTF8.GetString(bytes));
        var request = new PaginationRequest
        {
            Definition = serializer.LoadFromBytes(bytes),
            DataSources = new DataSourceRegistry { Catalog = catalog },
            OrderedGroupFields = ["Store"],
            Parameters = new Dictionary<string, object?> { ["Region"] = "A B" }
        };

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var first = server.RespondAsync("200 OK", "Content-Type: application/json",
            """{"items":[{"Store":1,"Amount":2},{"Store":1,"Amount":3}],"next":"?page=2&Region=A+B"}"""u8.ToArray());
        await using var pages = new ReportPaginator().StreamPagesAsync(request, timeout.Token).GetAsyncEnumerator();
        Assert.True(await pages.MoveNextAsync());
        Assert.Contains("Authorization: Bearer session1", await first);
        var texts = pages.Current.Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).ToList();
        Assert.Contains("Sale 2", texts);
        var second = server.RespondAsync("200 OK", "Content-Type: application/json",
            """{"items":[{"Store":1,"Amount":5},{"Store":2,"Amount":7}],"next":null}"""u8.ToArray());
        while (await pages.MoveNextAsync())
        {
            texts.AddRange(pages.Current.Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text));
        }
        var headers = await second;
        Assert.Contains("GET /orders?Region=A%20B&page=2 ", headers);
        Assert.Contains("Authorization: Bearer session2", headers);
        Assert.Equal(["Sale 2", "Sale 3", "Sale 5", "Total 10", "Sale 7", "Total 7"], texts);
    }

    [Theory]
    [InlineData("?page=2")]
    [InlineData("?Region=B&page=2")]
    public async Task DiscoverAsync_LinkAltersFixedArguments_RejectsContinuation(string link)
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = HttpResource.CreatePaged("orders", "Orders", _ => true, endpoint, "orders", "items",
            HttpPagination.ByNextLink("next", "page"), new HttpSourceArgument("Region", typeof(string), HttpArgumentLocation.Query));
        var binding = entry.Bind() with { Arguments = new(new Dictionary<string, string> { ["Region"] = "Region" }) };
        var capture = server.RespondAsync("200 OK", "Content-Type: application/json",
            Encoding.UTF8.GetBytes($$"""{"items":[],"next":"{{link}}"}"""));
        var catalog = new SourceCatalog([entry]);
        await Assert.ThrowsAsync<HttpSourceException>(async () =>
            await catalog.DiscoverAsync(binding, new Dictionary<string, object?> { ["Region"] = "A" }));
        Assert.Contains("GET /orders?Region=A ", await capture);
        Assert.False(server.Pending);
    }
}
