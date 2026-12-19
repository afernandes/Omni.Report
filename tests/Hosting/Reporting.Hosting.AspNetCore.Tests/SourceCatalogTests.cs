using Microsoft.Extensions.DependencyInjection;
using Reporting.DataSources;
using Xunit;

namespace Reporting.Hosting.AspNetCore.Tests;

public sealed class SourceCatalogTests
{
    [Fact]
    public void UseSourceCatalog_TwoScopes_IsolatesGrantsAndKeepsDirectSources()
    {
        using var services = new ServiceCollection()
            .AddReporting(builder =>
            {
                builder.DataSources.Register(JsonTable.Sample("""[{"Id":1}]"""));
                builder.UseSourceCatalog(_ => new SourceCatalog([]));
            }).BuildServiceProvider(validateScopes: true);
        using var first = services.CreateScope();
        using var second = services.CreateScope();
        var registry = first.ServiceProvider.GetRequiredService<DataSourceRegistry>();
        Assert.Same(first.ServiceProvider.GetRequiredService<SourceCatalog>(), registry.Catalog);
        Assert.NotSame(second.ServiceProvider.GetRequiredService<DataSourceRegistry>().Catalog, registry.Catalog);
        Assert.True(registry.TryGet("Json", out _));
    }
}
