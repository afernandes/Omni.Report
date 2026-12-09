using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AngleSharp.Html.Parser;
using Bunit;
using ClosedXML.Excel;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Output.Html;
using Reporting.Output.Pdf;
using Reporting.Serialization;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Theory]
    [InlineData("Equal", "Cliente", "Ana Souza", "12", 5240)]
    [InlineData("In", "Cliente", "Ana Souza|Carla Dias", "125", 21230)]
    [InlineData("Between", "Total", "=CDec(10)|=CDec(26)", "13", 3580)]
    [InlineData("TopN", "Total", "=2", "25", 18730)]
    public async Task Import_FilteredSales_PreservesRowsAndAmountsAcrossOutputs(
        string op, string field, string values, string ids, int cents)
    {
        var xml = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "sample-report.rdl"));
        var ns = xml.Root!.Name.Namespace;
        var importer = new RdlImporter { StrictMode = true };
        var original = importer.Import(xml);
        xml.Descendants(ns + "DataSet").Single().Add(new XElement(ns + "Filters",
            new XElement(ns + "Filter",
                new XElement(ns + "FilterExpression", $"=Fields!{field}.Value"),
                new XElement(ns + "Operator", op),
                new XElement(ns + "FilterValues", values.Split('|').Select(v => new XElement(ns + "FilterValue", v))))));

        var definition = importer.Import(xml);
        foreach (var serializer in new IReportSerializer[] { new RepxSerializer(), new RepJsonSerializer() })
        {
            definition = serializer.LoadFromBytes(serializer.SaveToBytes(definition));
        }

        // The sample schema is unchanged. Use unique product IDs to detect missing or duplicated rows.
        var sales = new[]
        {
            new { Cliente = "Ana Souza", Produto = "SKU1", Total = 25.00m },
            new { Cliente = "Ana Souza", Produto = "SKU2", Total = 27.40m },
            new { Cliente = "Bruno Lima", Produto = "SKU3", Total = 10.80m },
            new { Cliente = "Bruno Lima", Produto = "SKU4", Total = 4.50m },
            new { Cliente = "Carla Dias", Produto = "SKU5", Total = 159.90m }
        };
        var expected = ids.Select(id => sales[id - '1']).ToArray();
        var report = await Paginate(definition, sales);
        var reference = await Paginate(original, expected);
        Assert.Single(report.Pages);
        Assert.Equal(PageImage(reference), PageImage(report));

        void Check(string content)
        {
            var matches = Regex.Matches(content, @"SKU([1-5])[^\d]*(\d+)[.,](\d{2})");
            Assert.Equal(ids.Length, Regex.Matches(content, "SKU").Count);
            Assert.Equal(ids, string.Concat(matches.Select(m => m.Groups[1].Value)));
            var amounts = matches.Select(m => decimal.Parse(
                $"{m.Groups[2].Value}.{m.Groups[3].Value}", CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(expected.Select(row => row.Total), amounts);
            Assert.Equal(cents / 100m, amounts.Sum());
        }

        Check(string.Join(" ", report.Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text)));
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(report));
        Check(pdf.GetPage(1).Text);
        var html = Encoding.UTF8.GetString(new SvgHtmlExporter().ExportToBytes(report));
        Check(new HtmlParser().ParseDocument(html).Body!.TextContent);
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(report)));
        Check(string.Join(" ", workbook.Worksheets.SelectMany(s => s.CellsUsed())
            .Select(c => c.DataType == XLDataType.Number
                ? c.GetValue<decimal>().ToString("F2", CultureInfo.InvariantCulture) : c.GetString())));
    }

    private string PageImage(RenderedReport report)
    {
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = ReportViewerPageFormat.Png }));
        viewer.WaitForAssertion(() => Assert.StartsWith("data:image/png;base64,", viewer.Find(".page-image").GetAttribute("src")));
        return viewer.Find(".page-image").GetAttribute("src")!;
    }

    private static async Task<RenderedReport> Paginate<T>(ReportDefinition definition, T[] rows) where T : class
    {
        var sources = new DataSourceRegistry();
        sources.Register(new EnumerableDataSource<T>("Vendas", rows));
        return await new ReportPaginator().PaginateAsync(new PaginationRequest { Definition = definition, DataSources = sources });
    }
}
