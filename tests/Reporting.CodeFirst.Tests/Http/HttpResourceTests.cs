using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.WebService;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests.Http;

public sealed class HttpResourceTests
{
    private const string Json = "Content-Type: application/json";
    private static readonly Dictionary<string, object?> Empty = [];

    [Fact]
    public async Task PaginateAsync_ReopenedHttpBinding_UsesRuntimeArgumentsAndHostAuthentication()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true,
            authentication: _ => ValueTask.FromResult<AuthenticationHeaderValue?>(new("Bearer", "private-token")));
        var source = HttpResource.Create("orders", "Orders", _ => true, endpoint, "stores/{Store}/orders",
            WebServiceResponseFormat.Json, "items",
            new("Store", typeof(string), HttpArgumentLocation.Route),
            new("Query", typeof(string), HttpArgumentLocation.Query),
            new("X-Report-Region", typeof(string), HttpArgumentLocation.Header));
        var binding = source.Bind() with
        {
            Arguments = new(new Dictionary<string, string>
            {
                ["Store"] = "Branch",
                ["Query"] = "Filter",
                ["X-Report-Region"] = "Region"
            })
        };
        var catalog = new SourceCatalog([source]);
        var report = ReportBuilder.Create("Orders")
            .UseSourceCatalog(catalog)
            .Parameters(p => p.Add<string>("Branch").Add<string>("Filter").Add<string>("Region"))
            .DataSource("Orders", binding, new DataField("Product", typeof(string)))
            .DetailDataSet("Orders")
            .Detail(d => d.Height(10).Text(t => t.Expression("Fields.Product")).At(0, 0).Size(90, 10))
            .Build();
        Assert.False(server.Pending);
        var values = new Dictionary<string, object?> { ["Branch"] = "São Paulo", ["Filter"] = "A&B=1", ["Region"] = "South" };
        var capture = server.RespondAsync("200 OK", Json, """{"items":[{"Product":"Sample"}]}"""u8.ToArray());
        var snapshot = await catalog.DiscoverAsync(binding, values, testArguments: new Dictionary<string, string> { ["Store"] = "Draft" });
        Assert.Equal("Sample", Assert.Single(snapshot.Rows)["Product"]);
        Assert.Contains("GET /stores/Draft/orders?Query=A%26B%3D1 ", await capture);
        foreach (var serializer in new IReportSerializer[] { new OmniJsonSerializer(), new OmniPackageSerializer() })
        {
            var bytes = serializer.SaveToBytes(report.Definition);
            var definition = serializer.LoadFromBytes(bytes);
            Assert.Equal(binding, Assert.Single(definition.DataSources).Binding);
            var text = Encoding.UTF8.GetString(new OmniJsonSerializer().SaveToBytes(definition));
            Assert.DoesNotContain("Draft", text);
            Assert.DoesNotContain("private-token", text);
            Assert.DoesNotContain("127.0.0.1", text);
            Assert.False(server.Pending);
            var reopened = new Report(definition, new DataSourceRegistry { Catalog = catalog });
            var request = server.RespondAsync("200 OK", Json, """{"items":[{"Product":"Coffee"}]}"""u8.ToArray());
            var result = await reopened.PaginateAsync(values);
            Assert.Equal("Coffee", Assert.Single(result.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Text);
            var headers = await request;
            Assert.Contains("GET /stores/S%C3%A3o%20Paulo/orders?Query=A%26B%3D1 ", headers);
            Assert.Contains("X-Report-Region: South", headers);
            Assert.Contains("Authorization: Bearer private-token", headers);
        }
    }

    [Fact]
    public async Task DiscoverAsync_XmlResponse_UsesTheSharedNamespaceSelector()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = HttpResource.Create("items", "Items", _ => true, endpoint, "invoice",
            WebServiceResponseFormat.Xml, XmlSourcePath.Create("root/item", "urn:test"));
        var request = server.RespondAsync("200 OK", "Content-Type: application/xml",
            "<root xmlns='urn:test'><item id='001'/><item id='002'/></root>"u8.ToArray());
        var result = await new SourceCatalog([entry]).DiscoverAsync(entry.Bind(), Empty);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("001", result.Rows[0]["@id"]);
        Assert.Contains("Accept: application/xml", await request);
    }

    [Theory]
    [InlineData("302 Found", "Location: /other", "redirects")]
    [InlineData("401 Unauthorized", Json, "authentication")]
    [InlineData("403 Forbidden", Json, "authentication")]
    [InlineData("200 OK", "Content-Type: text/html", "format")]
    [InlineData("500 Error", Json, "could not complete")]
    public async Task DiscoverAsync_ErrorResponse_DoesNotFollowOrDiscloseBody(string status, string headers, string reason)
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = HttpResource.Create("api", "API", _ => true, endpoint, "items", WebServiceResponseFormat.Json);
        var request = server.RespondAsync(status, headers, "secret"u8.ToArray());
        var error = await Assert.ThrowsAsync<HttpSourceException>(() => new SourceCatalog([entry]).DiscoverAsync(entry.Bind(), Empty));
        Assert.Contains(reason, error.Message);
        Assert.DoesNotContain("secret", error.ToString());
        await request;
        Assert.False(server.Pending);
    }

    [Fact]
    public async Task DiscoverAsync_CompressedBody_EnforcesDecodedByteLimit()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = HttpResource.Create("api", "API", _ => true, endpoint, "items", WebServiceResponseFormat.Json);
        using var bytes = new MemoryStream();
        using (var gzip = new GZipStream(bytes, CompressionLevel.Fastest, true))
        {
            gzip.Write(Encoding.UTF8.GetBytes("[{\"Value\":\"" + new string('a', 8192) + "\"}]"));
        }
        Assert.True(bytes.Length < 256);
        var request = server.RespondAsync("200 OK", Json + "\r\nContent-Encoding: gzip", bytes.ToArray());
        var catalog = new SourceCatalog([entry]) { SampleBytes = 256 };
        await Assert.ThrowsAsync<HttpSourceException>(() => catalog.DiscoverAsync(entry.Bind(), Empty));
        await request;
    }

    [Fact]
    public async Task DiscoverAsync_StalledServer_HonorsCallerCancellation()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var entry = HttpResource.Create("api", "API", _ => true, endpoint, "items", WebServiceResponseFormat.Json);
        var catalog = new SourceCatalog([entry]);
        using var cancellation = new CancellationTokenSource();
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var request = catalog.DiscoverAsync(entry.Bind(), Empty, cancellationToken: cancellation.Token);
        using var client = await server.AcceptAsync(guard.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
    }

    [Fact]
    public async Task DiscoverAsync_StalledServer_HonorsTimeout()
    {
        using var server = new LoopbackService();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true, timeout: TimeSpan.FromMilliseconds(400));
        var entry = HttpResource.Create("api", "API", _ => true, endpoint, "items", WebServiceResponseFormat.Json);
        var catalog = new SourceCatalog([entry]);
        var error = await Assert.ThrowsAsync<HttpSourceException>(() => catalog.DiscoverAsync(entry.Bind(), Empty));
        Assert.Contains("timed out", error.Message);
    }

    [Fact]
    public async Task DiscoverAsync_InvalidContractOrDeniedAccess_NeverConnects()
    {
        using var server = new LoopbackService();
        Assert.Throws<ArgumentException>(() => new HttpReportEndpoint(server.Origin, IPAddress.Loopback));
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        Assert.Throws<ArgumentException>(() => HttpResource.Create("api", "API", _ => true, endpoint,
            "items", WebServiceResponseFormat.Json, "", new HttpSourceArgument("Authorization", typeof(string), HttpArgumentLocation.Header)));
        var allowed = true;
        var entry = HttpResource.Create("api", "API", _ => allowed, endpoint, "items/{Id}", WebServiceResponseFormat.Json,
            "", new HttpSourceArgument("Id", typeof(string), HttpArgumentLocation.Route));
        var catalog = new SourceCatalog([entry]);
        var args = new Dictionary<string, string> { ["Id"] = ".." };
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.DiscoverAsync(entry.Bind(), Empty, testArguments: args));
        allowed = false;
        args["Id"] = "valid";
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.DiscoverAsync(entry.Bind(), Empty, testArguments: args));
        Assert.False(server.Pending);
    }
}
