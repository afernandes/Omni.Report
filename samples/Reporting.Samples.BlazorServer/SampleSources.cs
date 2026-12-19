using System.Text;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.DataSources.Json;
using Reporting.DataSources.Csv;
using Reporting.DataSources.Xml;
using Reporting.DataSources.WebService;

namespace Reporting.Samples.BlazorServer;

internal static class SampleSources
{
    private const string Products = """"
        Code;Product;Price;Discount
        001;"Coffee; premium";19,95;
        002;"Tea ""Classic""";12,50;1,25
        003;Café;7,50;
        """";

    private const string Orders = """
        {
          "items": [
            { "Code": "001", "Amount": 19.95, "Customer": { "City": "London" } },
            { "Code": "002", "Amount": 40, "Customer": { "City": "Paris" } },
            { "Code": "003", "Amount": 7.50, "Discount": 1.20 }
          ],
          "stores": [ { "Name": "North" }, { "Name": "South" } ]
        }
        """;

    private static IReportDataSource CreateSource<T>(IEnumerable<T> items) => new EnumerableDataSource<T>("Sales", items);

    public static SourceCatalog Create(HttpReportEndpoint? endpoint = null)
    {
        var sales = new[] { new { Product = "Tea", Amount = 15.50m }, new { Product = "Coffee", Amount = 24m } };
        CatalogSource[] services = endpoint is null ? [] :
        [
            HttpResource.CreatePaged("api.orders", "Paged orders API", _ => true, endpoint,
                "sample-data/orders", "items", HttpPagination.ByCursor("next") with { MaxPages = 10, MaxRows = 100 }),
            HttpResource.Create("api.products", "Products API", _ => true, endpoint, "sample-data/products",
                WebServiceResponseFormat.Json, "items"),
            HttpResource.Create("api.invoice", "NF-e API", _ => true, endpoint, "sample-data/invoice",
                WebServiceResponseFormat.Xml, XmlSourcePath.Create("nfeProc/NFe/infNFe/det", "http://www.portalfiscal.inf.br/nfe")),
            HttpResource.Create("api.sales", "Sales API", _ => true, endpoint, "sample-data/sales/{Store}",
                WebServiceResponseFormat.Json, "items",
                new("Store", typeof(string), HttpArgumentLocation.Route),
                new("From", typeof(DateTime), HttpArgumentLocation.Query),
                new("X-Report-Region", typeof(string), HttpArgumentLocation.Header))
        ];
        return new([
            .. services,
            InventoryProvider.Register(),
            CatalogSource.Application("demo.sales", "Sales", _ => true,
                [new("Product", typeof(string)), new("Amount", typeof(decimal))],
                (_, _) => ValueTask.FromResult<IReportDataSource>(CreateSource(sales))),
            XmlResource.Create("demo.nfe", "NF-e", _ => true,
                _ => ValueTask.FromResult(typeof(SampleSources).Assembly.GetManifestResourceStream("Data.NFe.xml")
                    ?? throw new InvalidOperationException("Missing NF-e sample.")),
                XmlSourcePath.Create("nfeProc/NFe/infNFe/det", "http://www.portalfiscal.inf.br/nfe")),
            CsvResource.Create("demo.products", "Products", _ => true,
                _ => ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(Products))),
                new(Delimiter: ';'), "pt-BR"),
            JsonResource.Create("demo.orders", "Orders", _ => true,
                _ => ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(Orders))))
        ])
        { DelimitedReader = new CsvResource(), XmlReader = new XmlResource() };
    }
}
