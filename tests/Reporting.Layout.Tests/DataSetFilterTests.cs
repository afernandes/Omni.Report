using Reporting.Bands;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Parameters;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class DataSetFilterTests
{
    private static PaginationRequest Request(string filter, object? limit = null)
    {
        var registry = new DataSourceRegistry();
        Register(registry, "Sales",
        [
            new { Id = "A", Amount = 5.00m },
            new { Id = "B", Amount = 5.01m },
            new { Id = "C", Amount = 9.99m },
            new { Id = "D", Amount = 5.01m }
        ]);
        var detail = new DetailBand(Unit.FromMm(6), new([new TextBoxElement
        {
            Id = "id",
            Expression = "Fields.Id",
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(50), Unit.FromMm(6))
        }]), DataSetName: "Sales");
        return new PaginationRequest
        {
            Definition = new ReportDefinition("Sales", PageSetup.A4Portrait, detail)
            {
                DataSources = new([new DataSourceDefinition("Sales") { FilterExpression = filter }]),
                Parameters = new([
                    new ReportParameter("Choices", typeof(string), AllowMultiple: true),
                    new ReportParameter("Limit", typeof(int))
                ])
            },
            DataSources = registry,
            Parameters = new Dictionary<string, object?> { ["Choices"] = new[] { "A", "B" }, ["Limit"] = limit }
        };
    }

    private static void Register<T>(DataSourceRegistry registry, string name, T[] rows) where T : class
        => registry.Register(new EnumerableDataSource<T>(name, rows));

    private static async Task<string> Text(PaginationRequest request)
    {
        var report = await new ReportPaginator().PaginateAsync(request);
        return string.Concat(report.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().Select(p => p.Text));
    }

    [Theory]
    [InlineData("FilterBetween(Fields.Amount, 5, 5.01)", "ABD")]
    [InlineData("FilterEqual(Fields.Amount, 5.01)", "BD")]
    [InlineData("FilterEqual('007', '7')", "")]
    [InlineData("FilterEqual(Nothing, Nothing)", "ABCD")]
    [InlineData("FilterBetween(Nothing, 0, 1)", "")]
    [InlineData("FilterIn(Fields.Id, Parameters.Choices, 'D')", "ABD")]
    [InlineData("TopN(Fields.Amount, Parameters.Limit)", "BCD")]
    [InlineData("TopN(Fields.Amount, 0)", "")]
    [InlineData("TopN(Fields.Amount, 10)", "ABCD")]
    [InlineData("FilterIn(Fields.Id, Parameters.Choices) && TopN(Fields.Amount, 1)", "B")]
    [InlineData("TopN(Fields.Amount, 1) && FilterIn(Fields.Id, Parameters.Choices)", "")]
    [InlineData("TopN(Fields.Amount, 2) && TopN(Fields.Id, 2)", "CD")]
    [InlineData("Fields.Id == 'A' || Fields.Id == 'D'", "AD")]
    public async Task PaginateAsync_OrderedFilters_ReturnsExpectedIds(string filter, string ids)
        => Assert.Equal(ids, await Text(Request(filter, 2)));

    [Theory]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("1.2")]
    [InlineData("bad")]
    public async Task PaginateAsync_InvalidTopNParameter_RejectsTheReport(string? limit)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Text(Request("TopN(Fields.Amount, Parameters.Limit)", limit)));
        Assert.Contains("TopN", error.Message);
    }

    [Fact]
    public async Task PaginateAsync_SecondaryFilter_ExcludesHiddenLookupRows()
    {
        var request = Request("Fields.Id == 'B'");
        Register(request.DataSources, "Labels", new[]
        {
            new { Id = "B", Name = "Hidden" },
            new { Id = "B", Name = "Visible" }
        });
        var detail = request.Definition.Detail;
        var label = (TextBoxElement)detail.Elements[0] with
        {
            Expression = "Lookup(Fields.Id, Fields.Id, Fields.Name, 'Labels')"
        };
        var definition = request.Definition with
        {
            DataSources = new([request.Definition.DataSources[0],
                new DataSourceDefinition("Labels") { FilterExpression = "Fields.Name == 'Visible'" }]),
            Detail = detail with { Elements = new([label]) }
        };
        Assert.Equal("Visible", await Text(new PaginationRequest { Definition = definition, DataSources = request.DataSources }));
    }
}
