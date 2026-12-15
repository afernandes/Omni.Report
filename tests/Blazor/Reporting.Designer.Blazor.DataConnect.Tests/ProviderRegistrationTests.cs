using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.DataConnect.Tests;

public sealed class ProviderRegistrationTests
{
    [Fact]
    public async Task AddOmniReportDesignerDataConnect_ExternalProvider_RoutesOperationsAndDisposesConnections()
    {
        var provider = new ExternalDatabaseProvider();
        using var services = new ServiceCollection()
            .AddSingleton<DesignerDatabaseProvider>(provider)
            .AddOmniReportDesignerDataConnect()
            .BuildServiceProvider();
        using var scope = services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IDesignerDataConnect>();
        var info = Assert.Single(service.Providers, item => item.DisplayName == "Warehouse");
        var kind = info.Kind;
        var settings = info.ConnectionHint;
        Assert.True((await service.TestConnectionAsync(kind, settings)).Success);
        Assert.Equal("Products", Assert.Single((await service.ListSchemaAsync(kind, settings)).Tables).Name);
        Assert.Equal("Id", Assert.Single((await service.DiscoverSchemaAsync(kind, settings, "SELECT 1 AS Id")).Fields).Name);
        var preview = await service.PreviewAsync(kind, settings, "SELECT 1 AS Id UNION ALL SELECT 2", maxRows: 1);
        Assert.Equal(1L, Assert.Single(preview.Rows)["Id"]);
        Assert.Equal(4, provider.Disposals);
        var error = await service.PreviewAsync(kind, settings, "SELECT * FROM private_table");
        Assert.NotNull(error.Error);
        Assert.DoesNotContain("private_table", error.Error);
        Assert.Equal(5, provider.Disposals);
    }

    [Fact]
    public async Task ListSchemaAsync_CancellationAfterOpen_DisposesConnectionAndPropagatesCancellation()
    {
        using var source = new CancellationTokenSource();
        var provider = new ExternalDatabaseProvider { OnSchema = source.Cancel };
        var service = new DesignerDataConnect([provider], null, null);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ListSchemaAsync(provider.Info.Kind, provider.Info.ConnectionHint, source.Token));
        Assert.Equal(1, provider.Disposals);
    }

    [Fact]
    public void Constructor_DuplicateProviderId_RejectsRegistration()
    {
        Assert.Throws<ArgumentException>(() =>
            new DesignerDataConnect([new ExternalDatabaseProvider(), new ExternalDatabaseProvider()], null, null));
    }
}
