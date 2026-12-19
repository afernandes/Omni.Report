using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Reporting.DataSources;
using Reporting.DataSources.WebService;
using Xunit;

namespace Reporting.CodeFirst.Tests.Http;

public sealed class HttpPaginationTests
{
    private static Task<string> Respond(LoopbackService service, string json)
        => service.RespondAsync("200 OK", "Content-Type: application/json", Encoding.UTF8.GetBytes(json));

    private static CatalogSource Resource(HttpReportEndpoint endpoint, HttpPagination pagination,
        Func<SourceOperation, bool>? authorize = null)
        => HttpResource.CreatePaged("sales", "Sales", authorize ?? (_ => true), endpoint, "sales", "items", pagination);

    private static async Task<IReportDataSource> OpenAsync(CatalogSource entry)
        => await entry.Open(new SourceRequest("items", new Dictionary<string, object?>(), SourceOperation.Execute, null, null), default);

    [Theory]
    [InlineData(true, "page=0&pageSize=2", "page=1&pageSize=2")]
    [InlineData(false, "offset=0&limit=2", "offset=1&limit=2")]
    public async Task ReadAsync_NumericPages_FollowsShortPageUntilEmpty(bool numbered, string first, string second)
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = Resource(endpoint, numbered ? HttpPagination.ByPage(2, first: 0) : HttpPagination.ByOffset(2));
        var capture = Respond(server, """{"items":[{"id":7}]}""");
        var source = await OpenAsync(entry);
        Assert.Contains($"GET /sales?{first} ", await capture);
        await using var reader = source.ReadAsync().GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        Assert.Equal(7L, reader.Current["id"]);
        Assert.False(server.Pending);
        var last = Respond(server, """{"items":[]}""");
        Assert.False(await reader.MoveNextAsync());
        Assert.Contains($"GET /sales?{second} ", await last);
    }

    [Fact]
    public async Task DiscoverAsync_Cursor_EncodesTokenAndStopsAtSampleLimit()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = Resource(endpoint, HttpPagination.ByCursor("meta.next"));
        var catalog = new SourceCatalog([entry]) { SampleRows = 2 };
        var first = Respond(server, """{"items":[{"id":1}],"meta":{"next":"a+b&c=1"}}""");
        var read = catalog.DiscoverAsync(entry.Bind(), new Dictionary<string, object?>());
        Assert.Contains("GET /sales ", await first);
        var second = Respond(server, """{"items":[{"id":2},{"id":3}],"meta":{"next":"unused"}}""");
        var result = await read;
        Assert.Contains("GET /sales?cursor=a%2Bb%26c%3D1 ", await second);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(2L, result.Rows[1]["id"]);
        Assert.Equal("items", Assert.Single(result.Collections));
        Assert.False(server.Pending);
    }

    [Theory]
    [InlineData("https://example.org/sales?page=2")]
    [InlineData("/other?page=2")]
    [InlineData("?page=2&region=other")]
    [InlineData("?page=1&page=2")]
    [InlineData("?page=2#fragment")]
    [InlineData("//localhost/sales?page=2")]
    public async Task ReadAsync_UnapprovedNextLink_RejectsBeforeAuthentication(string link)
    {
        using var server = new LoopbackService();
        int calls = 0;
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true,
            authentication: _ => ValueTask.FromResult<AuthenticationHeaderValue?>(new("Bearer", (++calls).ToString())));
        var entry = Resource(endpoint, HttpPagination.ByNextLink("next", "page"));
        var response = Respond(server, $$"""{"items":[],"next":"{{link}}"}""");
        var source = await OpenAsync(entry);
        await response;
        await using var reader = source.ReadAsync().GetAsyncEnumerator();
        var error = await Assert.ThrowsAsync<HttpSourceException>(() => reader.MoveNextAsync().AsTask());
        Assert.DoesNotContain(link, error.Message);
        Assert.Equal(1, calls);
        Assert.False(server.Pending);
    }

    [Theory]
    [InlineData("page", "page limit")]
    [InlineData("row", "row limit")]
    [InlineData("bytes", "size limit")]
    [InlineData("repeat", "Repeated")]
    [InlineData("revoke", "denied")]
    public async Task ReadAsync_ExceededBudgetOrRevokedAccess_StopsWithError(string scenario, string reason)
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        const string payload = """{"items":[{"id":1}],"next":"opaque"}""";
        var options = HttpPagination.ByCursor("next") with
        {
            MaxBytes = scenario == "bytes" ? payload.Length : 4096,
            MaxPages = scenario == "page" ? 1 : 10,
            MaxRows = scenario == "row" ? 1 : 20
        };
        bool allowed = true;
        var entry = Resource(endpoint, options, _ => allowed);
        var first = Respond(server, payload);
        var source = await OpenAsync(entry);
        await first;
        await using var reader = source.ReadAsync().GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        allowed = scenario != "revoke";
        var second = scenario is "row" or "repeat" ? Respond(server, payload) : null;
        if (scenario == "repeat") Assert.True(await reader.MoveNextAsync());
        var error = await Assert.ThrowsAsync<HttpSourceException>(() => reader.MoveNextAsync().AsTask());
        if (second is not null) await second;
        Assert.Contains(reason, error.Message);
        Assert.DoesNotContain("opaque", error.Message);
        Assert.False(server.Pending);
    }

    [Fact]
    public async Task ReadAsync_CancelDuringNextRequest_StopsWaitingForResponse()
    {
        using var server = new LoopbackService();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true, authentication: _ =>
        {
            if (++calls == 2) started.SetResult();
            return ValueTask.FromResult<AuthenticationHeaderValue?>(new("Bearer", "session"));
        });
        using var cancellation = new CancellationTokenSource();
        var first = Respond(server, """{"items":[{"id":1}],"next":"more"}""");
        var source = await OpenAsync(Resource(endpoint, HttpPagination.ByCursor("next")));
        await first;
        await using var reader = source.ReadAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        var next = reader.MoveNextAsync().AsTask();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task ReadAsync_ShortFinalPage_StopsWithoutAnotherRequest()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var options = HttpPagination.ByPage(10) with { StopOnShortPage = true, MaxPages = 1 };
        var first = Respond(server, """{"items":[{"id":1}]}""");
        var source = await OpenAsync(Resource(endpoint, options));
        Assert.Contains("GET /sales?page=1&pageSize=10 ", await first);
        await using var reader = source.ReadAsync().GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        Assert.False(await reader.MoveNextAsync());
        Assert.False(server.Pending);
    }

    [Fact]
    public async Task ReadAsync_CancelBetweenResponses_DoesNotRequestAnotherPage()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        using var cancellation = new CancellationTokenSource();
        var first = Respond(server, """{"items":[{"id":1}],"next":"more"}""");
        var source = await OpenAsync(Resource(endpoint, HttpPagination.ByCursor("next")));
        await first;
        await using var reader = source.ReadAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.MoveNextAsync().AsTask());
        Assert.False(server.Pending);
    }
}
