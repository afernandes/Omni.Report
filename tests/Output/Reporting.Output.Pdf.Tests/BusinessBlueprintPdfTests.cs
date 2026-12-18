using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.Output;
using Reporting.Paper;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class BusinessBlueprintPdfTests
{
    private static async Task<PdfDocument> ExportAsync(ReportBlueprint plan, int size)
    {
        var source = ReportBuilder.Create("Data")
            .DataSource("Lines", Enumerable.Range(1, size).Select(i => new { Product = $"Item{i:000}", Amount = i * 2m }))
            .Build();
        var report = ReportBuilder.FromBlueprint(plan, source.Definition, source.DataSources);
        var rendered = await report.PaginateAsync();
        return PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(rendered));
    }

    [Theory]
    [InlineData(58)]
    [InlineData(80)]
    public async Task Export_ContinuousReceipt_PreservesRollWidthAndGrowsWithItems(int width)
    {
        var plan = new ReportBlueprint("Receipt", ReportTemplate.Thermal, PageSetup.A4Portrait,
            "Lines", ["Product", "Amount"], Total: "Amount").WithReceipt(width)
            .WithIdentity(new(Presentation: ReportPresentation.Compact));
        using var shortPdf = await ExportAsync(plan, 1);
        using var longPdf = await ExportAsync(plan, 60);
        Assert.Equal(1, shortPdf.NumberOfPages);
        Assert.Equal(1, longPdf.NumberOfPages);
        var first = shortPdf.GetPage(1);
        var last = longPdf.GetPage(1);
        // Skia rounds the PDF media box to whole points. Check both the exact stock and its nearest PDF point.
        Assert.Equal(width, plan.Page.PageWidth.ToMm(), 1);
        Assert.Equal(Math.Round(width * 72d / 25.4), (double)last.Width);
        Assert.Equal(first.Width, last.Width);
        Assert.True(last.Height > first.Height);
        Assert.Contains("Item060", last.Text);
        Assert.Contains("Total", last.Text);
        Assert.All(last.GetWords(), word => Assert.True(word.BoundingBox.Right <= last.Width + 1));
    }

    [Theory]
    [InlineData(14)]
    [InlineData(24)]
    public async Task Export_LabelStock_FillsLastPositionAndMovesNextRecordToNewSheet(int capacity)
    {
        var stock = capacity == 14 ? LabelStock.TwoBySeven : LabelStock.ThreeByEight;
        var plan = new ReportBlueprint("Labels", ReportTemplate.Labels, PageSetup.A4Portrait,
            "Lines", ["Product"]).WithLabels(stock);
        Assert.Equal(capacity, LabelStock.RowsPerColumn(plan.Page) * plan.Page.Columns);
        using var pdf = await ExportAsync(plan, capacity + 1);
        Assert.Equal(2, pdf.NumberOfPages);
        var sheet = pdf.GetPage(1);
        Assert.InRange(Math.Abs((double)sheet.Width * 25.4 / 72 - 210), 0, 0.1);
        Assert.InRange(Math.Abs((double)sheet.Height * 25.4 / 72 - 297), 0, 0.1);
        var labels = sheet.GetWords().Where(word => word.Text.StartsWith("Item", StringComparison.Ordinal)).ToArray();
        Assert.Equal(capacity, labels.Length);
        Assert.Equal(stock.Columns, labels.Select(word => Math.Round((double)word.BoundingBox.Left, 1)).Distinct().Count());
        Assert.Contains($"Item{capacity:000}", sheet.Text);
        Assert.DoesNotContain($"Item{capacity + 1:000}", sheet.Text);
        Assert.Contains($"Item{capacity + 1:000}", pdf.GetPage(2).Text);
    }

    [Fact]
    public async Task Export_LinkedInvoice_PrintsSeparateTotalsAndKeepsEmptyOrders()
    {
        var source = ReportBuilder.Create("Data")
            .DataSource("Orders", new[] { new { Id = 1, Name = "Alpha" }, new { Id = 2, Name = "Beta" }, new { Id = 3, Name = "Empty" } })
            .DataSource("Lines", new[] { new { OrderId = 2, Product = "Book", Amount = 17m },
                new { OrderId = 1, Product = "Cake", Amount = 11m }, new { OrderId = 1, Product = "Pie", Amount = 2m } })
            .Relation("OrderItems", "Orders", "Id", "Lines", "OrderId").Build();
        var plan = new ReportBlueprint("Invoice", ReportTemplate.Invoice, PageSetup.A4Portrait, "Orders", ["Name"])
            .WithInvoice("Company", "INV-123", null)
            .WithInvoiceItems("OrderItems", "Amount", new("Product"), new("Amount", Format: "N2"));
        var rendered = await ReportBuilder.FromBlueprint(plan, source.Definition, source.DataSources).PaginateAsync();
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(rendered));
        var text = pdf.GetPage(1).Text.Replace(',', '.');
        Assert.Contains("INV-123", text);
        Assert.Matches("Alpha.*Cake.*Pie.*Total.*13[.]00.*Beta.*Book.*Total.*17[.]00.*Empty.*Total.*0[.]00", text);
    }
}
