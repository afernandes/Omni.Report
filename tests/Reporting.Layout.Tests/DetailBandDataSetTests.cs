using FluentAssertions;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Xunit;

namespace Reporting.Layout.Tests;

public class DetailBandDataSetTests
{
    private static async Task<List<string>> RenderNames(string? dataSetName, string? primaryDataSource)
    {
        var registry = new DataSourceRegistry();
        registry.Register(new EnumerableDataSource<KeyValuePair<string, int>>("Fruits", [new("apple", 1), new("grape", 2)]));
        registry.Register(new EnumerableDataSource<KeyValuePair<string, int>>("Colors", [new("blue", 1), new("green", 2), new("pink", 3)]));

        var detail = new DetailBand(Unit.FromMm(6),
            new EquatableArray<ReportElement>([
                new TextBoxElement { Id = "t", Expression = "Item {Fields.Key}", Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(50), Unit.FromMm(6)) },
            ]),
            DataSetName: dataSetName);
        var def = new ReportDefinition("DS", PageSetup.A4Portrait, detail)
        {
            DataSources = new EquatableArray<DataSourceDefinition>([
                new DataSourceDefinition("Fruits"),
                new DataSourceDefinition("Colors"),
            ]),
        };
        var report = await new ReportPaginator().PaginateAsync(
            new PaginationRequest { Definition = def, DataSources = registry, PrimaryDataSource = primaryDataSource });
        return report.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().Select(t => t.Text).ToList();
    }

    [Fact]
    public async Task PaginateAsync_UnboundDetail_DoesNotReadAnUnusedDeclaredSource()
    {
        var unused = new AuditCountingSource(new EnumerableDataSource<int>("Sales", []), failOnRead: true);
        var registry = new DataSourceRegistry();
        registry.Register(unused);
        var definition = new ReportDefinition("Sales", PageSetup.A4Portrait, DetailBand.Empty)
        {
            DataSources = new EquatableArray<DataSourceDefinition>([new DataSourceDefinition("Sales")])
        };

        await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = definition,
            DataSources = registry,
            PrimaryDataSource = "Sales"
        });

        Assert.Equal(0, unused.Reads);
    }

    [Fact]
    public async Task PaginateAsync_UnboundDetail_PrintsOneVirtualRow()
    {
        var names = await RenderNames(dataSetName: null, primaryDataSource: null);
        names.Should().Equal("Item ");
    }

    [Fact]
    public async Task PaginateAsync_ExplicitDataSet_IteratesOnlyItsRows()
    {
        var names = await RenderNames(dataSetName: "Colors", primaryDataSource: null);
        names.Should().Equal("Item blue", "Item green", "Item pink");
    }

    [Fact]
    public async Task PaginateAsync_ExplicitDataSet_TakesPrecedenceOverRegionDefault()
    {
        var names = await RenderNames(dataSetName: "Colors", primaryDataSource: "Fruits");
        names.Should().Equal("Item blue", "Item green", "Item pink");
    }

    [Fact]
    public async Task PaginateAsync_RegionDefault_DoesNotBindTheDetail()
    {
        var names = await RenderNames(dataSetName: null, primaryDataSource: "Colors");
        names.Should().Equal("Item ");
    }
}
