using System.Text;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Csv;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class CsvBindingTests
{
    [Fact]
    public async Task ProjectAsync_RevokedResource_RejectsSameNamedRegistryFallback()
    {
        var granted = true;
        var reads = 0;
        var resource = CsvResource.Create("items", "Items", _ => granted, _ =>
        {
            reads++;
            return ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes("Code\n001\n")));
        });
        var report = ReportBuilder.Create("Products")
            .UseSourceCatalog(new SourceCatalog([resource]))
            .DataSource("Products", resource.Bind(), new DataField("Code", typeof(string)))
            .DetailDataSet("Products")
            .Analysis("Orders", "Products", new AnalysisColumn("Code", "Fields.Code"))
            .Build();
        var alternate = ReportBuilder.Create("Other").DataSource("Products", new[] { new { Code = "Hidden" } }).Build();
        report.DataSources.Register(alternate.DataSources.Get("Products"));
        var table = await report.ProjectAsync((_, _) => true);
        Assert.Equal("001", Assert.Single(Assert.Single(table.Rows)));
        granted = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => report.ProjectAsync((_, _) => true));
        Assert.Equal(1, reads);
    }

    [Fact]
    public void Save_DisabledQuoting_PreservesLiteralQuotes()
    {
        var binding = new SourceBinding("csv", "items", DelimitedText: new(Quote: null));
        var definition = ReportBuilder.Create("Products")
            .DataSource("Products", binding, new DataField("Code", typeof(string)))
            .Build().Definition;
        foreach (var serializer in new IReportSerializer[] { new OmniPackageSerializer(), new OmniJsonSerializer() })
        {
            var copy = serializer.LoadFromBytes(serializer.SaveToBytes(definition));
            Assert.Equal(binding, Assert.Single(copy.DataSources).Binding);
        }
    }

    [Fact]
    public async Task DataSource_ReopenedCsv_PreservesOptionsAndReadsNewValues()
    {
        var content = "001|'First|row'|10,25";
        var resource = CsvResource.Create("items", "Items", _ => true,
            _ => ValueTask.FromResult<Stream>(new MemoryStream(Encoding.Latin1.GetBytes(content))));
        var binding = resource.Bind() with
        {
            Culture = "pt-BR",
            DelimitedText = new('|', '\'', false, "iso-8859-1"),
            Paths = new(new Dictionary<string, string>
            {
                ["Code"] = "Column1",
                ["Title"] = "Column2",
                ["Price"] = "Column3"
            })
        };
        var catalog = new SourceCatalog([resource]);
        var report = ReportBuilder.Create("Products")
            .UseSourceCatalog(catalog)
            .DataSource("Products", binding, new DataField("Code", typeof(string)),
                new DataField("Title", typeof(string)), new DataField("Price", typeof(decimal)))
            .DetailDataSet("Products")
            .Detail(d => d.Height(10).Text(t => t.Expression("Fields.Title")).At(0, 0).Size(90, 10))
            .Build();
        var initial = await report.PaginateAsync();
        Assert.Equal("First|row", Assert.Single(initial.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Text);
        foreach (var serializer in new IReportSerializer[] { new OmniPackageSerializer(), new OmniJsonSerializer() })
        {
            var bytes = serializer.SaveToBytes(report.Definition);
            content = "002|'Café|new'|19,95";
            var copy = serializer.LoadFromBytes(bytes);
            Assert.Equal(binding, Assert.Single(copy.DataSources).Binding);
            var result = await new Report(copy, new DataSourceRegistry { Catalog = catalog }).PaginateAsync();
            Assert.Equal("Café|new", Assert.Single(result.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Text);
        }
    }
}
