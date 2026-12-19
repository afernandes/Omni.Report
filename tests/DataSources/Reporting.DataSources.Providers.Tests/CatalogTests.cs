using System.Text;
using Reporting.Data;
using Reporting.DataSources.Json;
using Xunit;

namespace Reporting.DataSources.Providers.Tests;

public sealed class CatalogTests
{
    [Fact]
    public async Task DiscoverAsync_NestedRows_PreservesIdentifiersAndWidensNullableTypes()
    {
        const string json = """
            {"items":[{"Code":"001","Price":null},{"Code":"002","Price":1},
            {"Price":1.50,"Address":{"City":"Paris"}}],"other":[]}
            """;
        var item = JsonResource.Create("orders", "Orders", _ => true,
            _ => ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(json))));
        var catalog = new SourceCatalog([item]);
        var result = await catalog.DiscoverAsync(item.Bind("items"), new Dictionary<string, object?>());
        Assert.Equal(["items", "other"], result.Collections);
        Assert.Equal(typeof(decimal), result.Fields.Single(f => f.Name == "Price").Type);
        Assert.Equal("001", result.Rows[0]["Code"]);
        Assert.Null(result.Rows[0]["Price"]);
        Assert.Equal("Paris", result.Rows[2]["Address.City"]);
        Assert.Throws<ArgumentException>(() => new SourceCatalog([item, item]));
    }

    [Fact]
    public async Task ReadAsync_LargeDocument_StopsAtSampleByteLimitAndHonorsCancellation()
    {
        var json = "[" + string.Join(',', System.Linq.Enumerable.Repeat("""{"Id":1}""", 100000)) + "]";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        await Assert.ThrowsAsync<InvalidDataException>(async () => await JsonTable.ReadAsync(stream, "", 4096, 50));
        Assert.Equal(4097, stream.Position);
        stream.Position = 0;
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await JsonTable.ReadAsync(stream, "", 4096, 50, new CancellationToken(true)));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public async Task Resolve_RevokedGrant_NeverFallsBackToNameOrReusesAnEarlierAuthorization()
    {
        var allowed = true;
        var item = JsonResource.Create("orders", "Orders", _ => allowed,
            _ => ValueTask.FromResult<Stream>(new MemoryStream("[{}]"u8.ToArray())));
        var registry = new DataSourceRegistry { Catalog = new([item]) };
        registry.Register(JsonTable.Sample("""[{"Code":"fallback"}]"""));
        var definition = new DataSourceDefinition("Json", Fields: new(new[] { new DataField("Code", typeof(string)) })) { Binding = item.Bind() };
        var source = registry.Resolve([definition], new Dictionary<string, object?>()).Get("Json");
        await foreach (var row in source.ReadAsync()) Assert.Null(row["Code"]);
        allowed = false;
        Assert.Empty(registry.Catalog.Available);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in source.ReadAsync()) Assert.Fail("A revoked resource returned data.");
        });
        Assert.IsType<JsonTable>(registry.Get("Json"));
    }

    [Fact]
    public async Task Sample_ChildCollections_ProjectsOnePathWithoutJoiningSiblingArrays()
    {
        var table = JsonTable.Sample("""
            {"orders":[{"lines":[{"Quantity":2}],"tags":[{"Id":1},{"Id":2}]},
            {"lines":[{"Quantity":3}]}]}
            """, "orders.lines");
        var quantities = new List<long>();
        await foreach (var row in table.ReadAsync()) quantities.Add(Assert.IsType<long>(row["Quantity"]));
        Assert.Equal([2L, 3L], quantities);
        Assert.Contains("orders.tags", table.Collections);
    }

    [Fact]
    public void ConvertValue_TextWithCulture_UsesDecimalWithoutRoundingIdentifiers()
    {
        Assert.Equal(1.25m, SourceCatalog.ConvertValue("1,25", typeof(decimal), "Price", "pt-BR"));
        Assert.Equal("001", SourceCatalog.ConvertValue("001", typeof(string), "Code"));
        Assert.Throws<InvalidOperationException>(() => SourceCatalog.ConvertValue(1.25m, typeof(long), "Id"));
    }
}
