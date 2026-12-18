using System.Globalization;
using ClosedXML.Excel;
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Paper;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class BlueprintMatrixExportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_NullableOrders_SeparatesValuesAndRowsInPdfAndExcel(bool byMaster)
    {
        var data = ReportBuilder.Create("Catalog")
            .DataSource("Stores", new[] { new { Id = 1, Name = "East" }, new { Id = 2, Name = "West" } })
            .DataSource("Sales", new[]
            {
                new { Store = 1, Branch = "Alpha", Month = "Jan", Amount = (decimal?)12m, Receipt = (int?)1 },
                new { Store = 1, Branch = "Alpha", Month = "Jan", Amount = (decimal?)null, Receipt = (int?)null },
                new { Store = 2, Branch = "Beta", Month = "Jan", Amount = (decimal?)24m, Receipt = (int?)2 }
            })
            .Relation("StoreSales", "Stores", "Id", "Sales", "Store").Build();
        var plan = new ReportBlueprint("Orders", ReportTemplate.Matrix, PageSetup.A4Portrait, "Sales")
            .WithMatrix([new("Branch")], [new("Month")],
                new("Amount", "Revenue", Format: "0"), new("Receipt", "Orders", TablixAggregation.Count),
                new(null, "Rows", TablixAggregation.Count))
            .WithMatrixTotals(true, false);
        if (byMaster) plan = plan.ForMaster("Stores", "StoreSales", "Name");
        var report = ReportBuilder.FromBlueprint(plan, data.Definition, data.DataSources);
        var rendered = await report.PaginateAsync();
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(rendered));
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(rendered)));
        var words = pdf.GetPage(1).GetWords().ToArray();
        foreach (var (label, expected) in new Dictionary<string, int[]> { ["Alpha"] = [12, 1, 2], ["Beta"] = [24, 1, 1] })
        {
            var row = Assert.Single(words, w => w.Text == label);
            var values = words.Where(w => w.BoundingBox.Left > row.BoundingBox.Right &&
                Math.Abs(w.BoundingBox.Bottom - row.BoundingBox.Bottom) < 2).OrderBy(w => w.BoundingBox.Left);
            Assert.Equal(expected, values.Select(w => int.Parse(w.Text, CultureInfo.InvariantCulture)).ToArray());
            var cell = workbook.Worksheet(1).CellsUsed().Single(c => c.GetString() == label);
            Assert.Equal(expected, Enumerable.Range(1, 3).Select(index => cell.CellRight(index).GetValue<int>()).ToArray());
        }
        Assert.Equal(byMaster, words.Any(w => w.Text == "East"));
        Assert.Equal(byMaster, words.Any(w => w.Text == "West"));
        if (!byMaster) Assert.Contains(words, word => word.Text == "36");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_TallWideMatrix_RepeatsMeasuresAndPreservesBothEnds(bool byMaster)
    {
        var rows = from index in Enumerable.Range(1, 85)
                   from month in Enumerable.Range(1, 6)
                   select new { Parent = 1, Region = "North", Store = $"S{index:000}", Month = $"M{month}", Amount = 1m };
        var data = ReportBuilder.Create("Catalog").DataSource("Regions", new[] { new { Id = 1 } })
            .DataSource("Sales", rows).Relation("Lines", "Regions", "Id", "Sales", "Parent").Build();
        var plan = new ReportBlueprint("Revenue", ReportTemplate.Matrix, PageSetup.A4Portrait, "Sales")
            .WithMatrix([new("Region"), new("Store")], [new("Month")],
                new("Amount", "Revenue", Format: "0"), new(null, "Orders", TablixAggregation.Count));
        if (byMaster) plan = plan.ForMaster("Regions", "Lines");
        var report = ReportBuilder.FromBlueprint(plan with { MinColumnWidthMm = 26 }, data.Definition, data.DataSources);
        var rendered = await report.PaginateAsync();
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(rendered));
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(rendered)));
        Assert.True(pdf.NumberOfPages >= 6);
        var pages = pdf.GetPages().Select(p => p.GetWords().Select(w => w.Text).ToArray()).ToArray();
        Assert.Contains(pages, p => p.Contains("M1") && p.Contains("S001") && !p.Contains("M6"));
        Assert.Contains(pages, p => p.Contains("M6") && p.Contains("S085") && !p.Contains("S001"));
        Assert.Contains(pages, p => p.Contains("510"));
        var cells = workbook.Worksheets.SelectMany(sheet => sheet.CellsUsed()).Select(c => c.GetString()).ToHashSet();
        foreach (var value in new[] { "S001", "S085", "M1", "M6", "Revenue", "Orders", "510" }) Assert.Contains(value, cells);
    }
}
