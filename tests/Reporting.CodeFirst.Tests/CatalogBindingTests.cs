using Reporting.Data;
using Reporting.DataSources;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class CatalogBindingTests
{
    [Fact]
    public async Task DataSource_ReopenedDefinition_UsesCurrentResourceAndProjectedField()
    {
        var city = "Paris";
        var opens = 0;
        var item = new CatalogSource("custom", "cities", "Cities", _ => true, (request, _) =>
        {
            opens++;
            Assert.Equal(7L, request.Arguments["region"]);
            return ValueTask.FromResult<IReportDataSource>(JsonTable.Sample(
                $$$"""[{"Address":{"City":"{{{city}}}"}}]"""));
        })
        { Arguments = [new("region", typeof(long))] };
        var binding = item.Bind() with
        {
            Paths = new(new Dictionary<string, string> { ["City"] = "Address.City" }),
            Arguments = new(new Dictionary<string, string> { ["region"] = "RegionId" })
        };
        var report = ReportBuilder.Create("Orders")
            .UseSourceCatalog(new([item]))
            .DataSource("Orders", binding, new DataField("City", typeof(string)))
            .DetailDataSet("Orders")
            .Detail(d => d.Height(10).Text(t => t.Expression("Fields.City")).At(0, 0).Size(90, 10))
            .Build();
        var values = new Dictionary<string, object?> { ["RegionId"] = 7 };
        foreach (var serializer in new IReportSerializer[] { new OmniJsonSerializer(), new OmniPackageSerializer() })
        {
            var before = opens;
            var bytes = serializer.SaveToBytes(report.Definition);
            var definition = serializer.LoadFromBytes(bytes);
            Assert.Equal(binding, Assert.Single(definition.DataSources).Binding);
            Assert.Equal(before, opens);
            city = before == 0 ? "London" : "Berlin";
            var reopened = new Report(definition, new DataSourceRegistry { Catalog = new([item]) });
            var output = await reopened.PaginateAsync(values);
            Assert.Equal(city, Assert.Single(output.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Text);
            Assert.True(opens > before);
        }
    }
}
