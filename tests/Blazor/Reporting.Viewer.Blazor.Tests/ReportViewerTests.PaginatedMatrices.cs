using System.Globalization;
using Bunit;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_TallAndWideMatrix_PreservesPageContentsAndBothTotals(bool byStore)
    {
        var report = Sample24_PaginatedSalesMatrix.Build(byStore);
        var rendered = await report.PaginateAsync();
        var pages = rendered.Pages.Select(page =>
        {
            var texts = page.Primitives.OfType<DrawTextPrimitive>().Where(t => !string.IsNullOrWhiteSpace(t.Text)).ToArray();
            foreach (var text in texts)
            {
                Assert.True(text.Bounds.Y >= page.PageSetup.Margins.Top && text.Bounds.Bottom <= page.PageSetup.PageHeight - page.PageSetup.Margins.Bottom);
                Assert.True(text.Bounds.X >= page.PageSetup.Margins.Left && text.Bounds.Right <= page.PageSetup.PageWidth - page.PageSetup.Margins.Right);
            }
            return texts.GroupBy(t => t.Bounds.Y).OrderBy(g => g.Key.Mils)
                .Select(g => string.Join(" ", g.OrderBy(t => t.Bounds.X.Mils).Select(t => t.Text))).ToArray();
        }).ToArray();
        CheckMatrixTiles(pages, byStore);

        Services.AddSingleton<IReportExporter>(new ExcelExporter());
        var exports = new Dictionary<string, byte[]>();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
        var viewer = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, prepared)
            .Add(v => v.OnExported, args => { exports.Add(args.Extension, args.Bytes); }));

        for (int i = 0; i < pages.Length; i++)
        {
            viewer.Find(".page-input").Change((i + 1).ToString(CultureInfo.InvariantCulture));
            var expected = rendered.Pages[i].Primitives.OfType<DrawTextPrimitive>()
                .Select(text => text.Text).Where(text => !string.IsNullOrWhiteSpace(text));
            Assert.Equal(expected, viewer.FindAll(".page-svg svg text").Select(node => node.TextContent));
        }
        foreach (string format in new[] { "PDF", "XLSX" })
        {
            await viewer.Find($"button[title='Export {format}']").ClickAsync(new MouseEventArgs());
            if (format == "XLSX") await viewer.Find(".excel-submit").ClickAsync(new MouseEventArgs());
        }

        using var pdf = PdfDocument.Open(exports["pdf"]);
        Assert.Equal(pages.Length, pdf.NumberOfPages);
        using var workbook = new XLWorkbook(new MemoryStream(exports["xlsx"]));
        var sheet = Assert.Single(workbook.Worksheets);
        int rowIndex = 0;
        var expectedBreaks = new List<int>();
        for (int i = 0; i < pages.Length; i++)
        {
            var words = pdf.GetPage(i + 1).GetWords().OrderByDescending(w => w.BoundingBox.Bottom).ToList();
            var pdfRows = new List<string>();
            while (words.Count > 0)
            {
                double baseline = words[0].BoundingBox.Bottom;
                var row = words.TakeWhile(w => baseline - w.BoundingBox.Bottom < 2).OrderBy(w => w.BoundingBox.Left).ToArray();
                pdfRows.Add(string.Join(" ", row.Select(w => w.Text)));
                words.RemoveRange(0, row.Length);
            }
            Assert.Equal(pages[i], pdfRows);

            if (i > 0) expectedBreaks.Add(rowIndex);
            foreach (var row in pages[i])
            {
                var cells = sheet.Row(++rowIndex).CellsUsed().ToArray();
                var tokens = row.Split(' ');
                if (tokens[0] == "Total" || tokens[0].StartsWith('P'))
                {
                    Assert.Equal(tokens[0], cells[0].GetString());
                    Assert.Equal(tokens.Length, cells.Length);
                    for (int col = 1; col < cells.Length; col++)
                    {
                        Assert.Equal(XLDataType.Number, cells[col].DataType);
                        Assert.Equal(col + 1, cells[col].Address.ColumnNumber);
                        Assert.Equal(decimal.Parse(tokens[col], CultureInfo.InvariantCulture), cells[col].GetValue<decimal>());
                    }
                }
                else
                {
                    Assert.Equal(row, string.Join(" ", cells.Select(c => c.GetString())));
                    if (tokens[0] is "Store" or "All")
                    {
                        Assert.Equal(Enumerable.Range(0, cells.Length).Select(n => n == 0 ? 1 : n * 2),
                            cells.Select(c => c.Address.ColumnNumber));
                    }
                }
            }
        }
        Assert.Equal(rowIndex, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal(expectedBreaks, sheet.PageSetup.RowBreaks);
    }

    private static void CheckMatrixTiles(string[][] pages, bool byStore)
    {
        string scope = "All";
        var labels = new List<string>();
        var seen = new HashSet<(string Scope, string Product, string Period)>();
        var tiles = new List<(string Scope, string[] Products, string[] Periods)>();
        int emptyMessages = 0;
        foreach (var page in pages)
        {
            Assert.NotEmpty(page);
            for (int i = 0; i < page.Length; i++)
            {
                string line = page[i];
                if (line.StartsWith("Store: "))
                {
                    scope = line["Store: ".Length..];
                    labels.Add(scope);
                    continue;
                }
                if (line == "No sales")
                {
                    Assert.Equal("West", scope);
                    emptyMessages++;
                    continue;
                }
                var header = line.Split(' ');
                Assert.Contains(header[0], new[] { "All", "Store" });
                if (header[0] == "All") scope = "All";
                else Assert.Contains(scope, new[] { "North", "South" });
                var periods = header[1..];
                Assert.Equal(string.Join(" ", periods.Select(_ => "Amount Qty")), page[++i]);
                var products = new List<string>();
                while (i + 1 < page.Length && (page[i + 1].StartsWith('P') || page[i + 1].StartsWith("Total ")))
                {
                    var cells = page[++i].Split(' ');
                    products.Add(cells[0]);
                    Assert.Equal(1 + 2 * periods.Length, cells.Length);
                    for (int col = 0; col < periods.Length; col++)
                    {
                        Assert.True(seen.Add((scope, cells[0], periods[col])), $"Duplicate {scope}/{cells[0]}/{periods[col]}");
                        int[] stores = scope switch { "North" => [1], "South" => [2], _ => [1, 2] };
                        var records = from store in stores
                                      from product in Enumerable.Range(1, 12)
                                      from period in Enumerable.Range(1, 4)
                                      where (cells[0] == "Total" || cells[0] == $"P{product:00}")
                                         && (periods[col] == "Total" || periods[col] == $"M{period:00}")
                                      select store * 100m + product + period / 100m;
                        Assert.Equal(records.Sum(), decimal.Parse(cells[1 + 2 * col], CultureInfo.InvariantCulture));
                        Assert.Equal(records.Count(), decimal.Parse(cells[2 + 2 * col], CultureInfo.InvariantCulture));
                    }
                }
                Assert.NotEmpty(products);
                tiles.Add((scope, products.ToArray(), periods));
            }
        }
        Assert.Equal(byStore ? new[] { "North", "South", "West" } : Array.Empty<string>(), labels);
        Assert.Equal(byStore ? 1 : 0, emptyMessages);
        Assert.Equal((byStore ? 3 : 1) * 13 * 5, seen.Count);
        foreach (var group in tiles.GroupBy(t => t.Scope))
        {
            var orderedProducts = new List<string>();
            var bands = group.Chunk(3).ToArray();
            Assert.True(bands.Length > 1);
            foreach (var band in bands)
            {
                Assert.Equal(3, band.Length);
                Assert.Equal(new[] { "M01", "M02" }, band[0].Periods);
                Assert.Equal(new[] { "M03", "M04" }, band[1].Periods);
                Assert.Equal(new[] { "Total" }, band[2].Periods);
                Assert.All(band, tile => Assert.Equal(band[0].Products, tile.Products));
                orderedProducts.AddRange(band[0].Products);
            }
            Assert.Equal(Enumerable.Range(1, 12).Select(n => $"P{n:00}").Append("Total"), orderedProducts);
        }
    }
}
