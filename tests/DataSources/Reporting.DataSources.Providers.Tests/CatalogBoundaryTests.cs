using Reporting.Data;
using Reporting.DataSources.Json;
using Xunit;

namespace Reporting.DataSources.Providers.Tests;

public sealed class CatalogBoundaryTests
{
    private static readonly Dictionary<string, object?> Empty = [];

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public async Task Resolve_SampleLimits_UsesSmallerBoundAndReportsTruncation(int hostLimit, int previewLimit)
    {
        var entry = new CatalogSource("external", "orders", "Orders", _ => true, (request, _) =>
        {
            if (request.Operation == SourceOperation.Sample) Assert.Equal(1, request.RowLimit);
            else Assert.Null(request.RowLimit);
            return ValueTask.FromResult<IReportDataSource>(JsonTable.Sample("""[{"Id":1},{"Id":2},{"Id":3}]"""));
        });
        var definition = new DataSourceDefinition("Sales") { Binding = entry.Bind() };
        var registry = new DataSourceRegistry { Catalog = new([entry]) { SampleRows = hostLimit } };
        var session = new PreviewDataSession(previewLimit);
        var preview = session.Wrap(registry).Resolve([definition], Empty).Get("Sales");
        Assert.Equal(1, await CountAsync(preview));
        Assert.True(session.ReachedLimit);
        Assert.Equal(1, session.Counts["Sales"]);
        Assert.Equal(3, await CountAsync(registry.Resolve([definition], Empty).Get("Sales")));
    }

    [Fact]
    public async Task Resolve_SeparateTenants_EnforcesPerOperationPermissionsOnEveryRead()
    {
        var reads = 0;
        var allowed = true;
        CatalogSource Entry(bool tenant) => JsonResource.Create("orders", "Orders",
            operation => tenant && (operation != SourceOperation.Execute || allowed),
            _ =>
            {
                reads++;
                return ValueTask.FromResult<Stream>(new MemoryStream("""[{"Id":1}]"""u8.ToArray()));
            });
        var first = Entry(true);
        var definition = new DataSourceDefinition("Json") { Binding = first.Bind() };
        var registry = new DataSourceRegistry { Catalog = new([first]) };
        var preview = new PreviewDataSession().Wrap(registry).Resolve([definition], Empty).Get("Json");
        Assert.Equal(1, await CountAsync(preview));
        var live = registry.Resolve([definition], Empty).Get("Json");
        allowed = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => CountAsync(live));
        allowed = true;
        Assert.Equal(1, await CountAsync(live));
        var second = new DataSourceRegistry { Catalog = new([Entry(false)]) };
        second.Register(JsonTable.Sample("""[{"Id":"fallback"}]"""));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CountAsync(second.Resolve([definition], Empty).Get("Json")));
        Assert.Equal(2, reads);
    }

    [Fact]
    public void ConvertValue_FractionalParameter_RejectsImplicitRounding()
    {
        Assert.Throws<InvalidOperationException>(() => SourceCatalog.ConvertValue(2.5d, typeof(int), "Count"));
        Assert.Throws<InvalidOperationException>(() => SourceCatalog.ConvertValue(3.5f, typeof(long), "Count"));
    }

    private static async Task<int> CountAsync(IReportDataSource source)
    {
        var count = 0;
        await foreach (var _ in source.ReadAsync()) count++;
        return count;
    }
}
