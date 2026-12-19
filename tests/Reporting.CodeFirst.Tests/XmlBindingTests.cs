using System.Text;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Xml;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class XmlBindingTests
{
    [Fact]
    public async Task DataSource_ReopenedXml_UsesNamespaceUriAndFreshRecords()
    {
        const string uri = "http://www.portalfiscal.inf.br/nfe";
        var content = $"<NFe xmlns='{uri}'><det nItem='1'><prod><xProd>Tea</xProd></prod></det></NFe>";
        var resource = XmlResource.Create("invoice", "NF-e", _ => true,
            _ => ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(content))),
            XmlSourcePath.Create("NFe/det", uri));
        var binding = resource.Bind() with
        {
            Paths = new(new Dictionary<string, string>
            {
                ["Item"] = "@nItem",
                ["Product"] = XmlSourcePath.Create("prod/xProd", uri)
            })
        };
        var catalog = new SourceCatalog([resource]);
        var report = ReportBuilder.Create("Invoice")
            .UseSourceCatalog(catalog)
            .DataSource("Items", binding, new DataField("Item", typeof(long)), new DataField("Product", typeof(string)))
            .DetailDataSet("Items")
            .Detail(d =>
            {
                d.Height(10);
                d.Text(t => t.Expression("Fields.Item")).At(0, 0).Size(20, 10);
                d.Text(t => t.Expression("Fields.Product")).At(25, 0).Size(90, 10);
            })
            .Build();
        var initial = await report.PaginateAsync();
        Assert.Equal(["1", "Tea"], initial.Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(text => text.Text));
        foreach (var serializer in new IReportSerializer[] { new OmniPackageSerializer(), new OmniJsonSerializer() })
        {
            var bytes = serializer.SaveToBytes(report.Definition);
            content = $"<i:NFe xmlns:i='{uri}'><i:det nItem='2'><i:prod><i:xProd>Coffee</i:xProd></i:prod></i:det></i:NFe>";
            var copy = serializer.LoadFromBytes(bytes);
            Assert.Equal(binding, Assert.Single(copy.DataSources).Binding);
            var result = await new Report(copy, new DataSourceRegistry { Catalog = catalog }).PaginateAsync();
            Assert.Equal(["2", "Coffee"], result.Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(text => text.Text));
        }
    }
}
