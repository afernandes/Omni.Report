using Microsoft.Extensions.DependencyInjection;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Maps;
using Reporting.Paper;
using Xunit;

namespace Reporting.Hosting.Tests;

public sealed class MapCatalogTests
{
    private const string Polygon = """{"type":"Polygon","coordinates":[[[0,0],[0,1],[1,1],[0,0]]]}""";
    private const string EmptyGeometry = """{"type":"GeometryCollection","geometries":[]}""";

    [Fact]
    public async Task PaginateAsync_ConcurrentHostsWithSameKey_UsesIsolatedShapes()
    {
        var key = Guid.NewGuid().ToString("N");
        MapShapeRegistry.Register(key, Polygon);
        var one = MapShapeCatalog.Empty.With(key.ToUpperInvariant(), Polygon);
        var two = one.With(key, $$$"""{"type":"FeatureCollection","features":[{"type":"Feature","geometry":{{{Polygon}}}},{"type":"Feature","geometry":{{{Polygon}}}}]}""");
        using var first = Host(one);
        using var second = Host(two);
        var jobs = Enumerable.Range(0, 20).Select(index => Task.Run(async () =>
        {
            var provider = index % 2 == 0 ? first : second;
            Assert.Equal(index % 2 + 1, await CountAsync(provider, key));
        }));
        await Task.WhenAll(jobs);
        Assert.Equal(0, await CountAsync(first, key, MapShapeCatalog.Empty));
        Assert.Equal(2, await CountAsync(first, key, two));
        Assert.Equal(1, await CountAsync(second, key, MapShapeCatalog.Empty, Polygon));
    }

    [Fact]
    public async Task PaginateAsync_GlobalRegistrationChanges_PreservesCapturedCatalog()
    {
        var key = Guid.NewGuid().ToString("N");
        MapShapeRegistry.Register(key, Polygon);
        using var host = Host(MapShapeRegistry.Snapshot());
        MapShapeRegistry.Register(key, EmptyGeometry);
        Assert.Equal(1, await CountAsync(host, key));
        using var defaults = new ServiceCollection().AddReporting().BuildServiceProvider();
        Assert.Equal(0, await CountAsync(defaults, key));
    }

    private static ServiceProvider Host(MapShapeCatalog catalog)
        => new ServiceCollection().AddReporting(builder => builder.UseMapShapes(catalog)).BuildServiceProvider();

    private static async Task<int> CountAsync(ServiceProvider host, string key,
        MapShapeCatalog? catalog = null, string? inline = null)
    {
        var map = new MapElement
        {
            Bounds = new Rectangle(0.Mm(), 0.Mm(), 100.Mm(), 60.Mm()),
            ShapeSet = key,
            ShapesGeoJson = inline
        };
        var report = await host.GetRequiredService<IReportPaginator>().PaginateAsync(new PaginationRequest
        {
            Definition = new ReportDefinition("Map", PageSetup.A4Portrait,
                new DetailBand(60.Mm(), EquatableArray.Create<ReportElement>(map))),
            DataSources = new DataSourceRegistry(),
            MapShapes = catalog
        });
        return report.Pages[0].Primitives.OfType<DrawPolygonPrimitive>().Count();
    }
}
