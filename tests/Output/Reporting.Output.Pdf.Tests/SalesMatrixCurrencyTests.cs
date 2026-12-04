using System.Globalization;
using ClosedXML.Excel;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Output;
using Reporting.Output.Excel;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class SalesMatrixCurrencyTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Export_FractionalCentsAndNullableReceipts_AgreeAcrossPdfAndWorkbook(bool negative, bool reverse)
    {
        decimal halfCent = negative ? -0.005m : 0.005m;
        decimal cent = 2 * halfCent;
        var sales = new[]
        {
            new { Store = "A", Month = "Jan", Amount = halfCent, Receipt = (string?)"One" },
            new { Store = "B", Month = "Jan", Amount = halfCent, Receipt = (string?)null },
        };
        var culture = CultureInfo.GetCultureInfo("en-US");
        var report = ReportBuilder.Create("Rounded sales").Culture(culture)
            .DataSource("Sales", reverse ? sales.Reverse() : sales)
            .ReportHeader(h => h.Height(10).Tablix(m => m.RowGroup("Fields.Store").ColumnGroup("Fields.Month")
                .Measure("Amount", "Fields.Amount", style: s => s with { Format = "C2" })
                .Measure("Receipts", "Fields.Receipt", TablixAggregation.Count)
                .Measure("Records", "Fields.Amount", TablixAggregation.Count)
                .RowSubtotals().TotalLabels(grandTotal: "All")).At(0, 0).Size(160, 10))
            .Detail(d => d.Height(0)).Build();
        var rendered = await report.PaginateAsync();
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(rendered));
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(rendered)));
        var words = pdf.GetPage(1).GetWords().ToList();
        var sheet = workbook.Worksheet(1);
        var expected = new Dictionary<string, decimal[]> { ["A"] = [cent, 1, 1], ["B"] = [0, 0, 1], ["All"] = [cent, 1, 2] };
        foreach (var (label, values) in expected)
        {
            var excel = sheet.CellsUsed().Single(c => c.GetString() == label);
            var row = words.Single(w => w.Text == label);
            var numbers = words.Where(w => w.BoundingBox.Left > row.BoundingBox.Right
                    && Math.Abs(w.BoundingBox.Bottom - row.BoundingBox.Bottom) < 2)
                .OrderBy(w => w.BoundingBox.Left)
                .Select(w => decimal.Parse(w.Text, NumberStyles.Currency, culture));
            numbers.Should().Equal(values);
            for (int i = 0; i < values.Length; i++)
            {
                var cell = excel.CellRight(i + 1);
                cell.DataType.Should().Be(XLDataType.Number);
                cell.GetValue<decimal>().Should().Be(values[i]);
            }
        }
    }
}
