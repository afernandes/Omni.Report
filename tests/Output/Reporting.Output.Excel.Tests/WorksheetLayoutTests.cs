using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Output;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class WorksheetLayoutTests
{
    [Fact]
    public async Task Export_DetailOnly_DoesNotInferHeaderOrTotalFromLabels()
    {
        var report = ReportBuilder.Create("Items")
            .Detail(d => d.Height(10).Label("Total").At(0, 0).Size(30, 6))
            .Build();
        using var workbook = await ExportAsync(report);
        var sheet = workbook.Worksheet(1);
        Assert.Equal(0, sheet.SheetView.SplitRow);
        Assert.False(sheet.Cell("A1").Style.Font.Bold);
    }

    [Fact]
    public async Task Export_RepeatedTwoLineHeader_FreezesOnlyFirstOccurrence()
    {
        var report = ReportBuilder.Create("Orders")
            .PageHeader(h => h.Height(16)
                .Label("Description").At(0, 0).Size(60, 6)
                .Label("Total").At(0, 8).Size(60, 6))
            .DataSource("Orders", Enumerable.Range(1, 90).Select(id => new { Id = id }))
            .DetailDataSet("Orders")
            .Detail(d => d.Height(10).Text("{Fields.Id}").At(0, 0).Size(60, 6))
            .Build();
        using var workbook = await ExportAsync(report);
        var sheet = workbook.Worksheet(1);
        Assert.True(sheet.CellsUsed().Count(c => c.GetString() == "Description") > 1);
        Assert.Equal(2, sheet.SheetView.SplitRow);
        Assert.NotEmpty(sheet.PageSetup.RowBreaks);
    }

    [Theory]
    [InlineData(" 'A:B/C*D?E[F]G\\H' ", "A_B_C_D_E_F_G_H")]
    [InlineData("  ", "Report")]
    [InlineData("History", "History_")]
    [InlineData("123456789012345678901234567890😀", "123456789012345678901234567890")]
    public async Task Export_InvalidSheetName_WritesSafeName(string name, string expected)
    {
        var report = ReportBuilder.Create("Orders").Detail(d => d.Height(10).Label("Item")).Build();
        using var workbook = await ExportAsync(report, new ExcelExportOptions { SheetName = name });
        Assert.Equal(expected, workbook.Worksheet(1).Name);
    }

    [Theory]
    [InlineData(false, 1, 0)]
    [InlineData(true, 0, 0)]
    [InlineData(true, 1, 1)]
    [InlineData(true, 50, 2)]
    public async Task Export_ExplicitFreeze_RespectsLimitsAndDisableSwitch(bool enabled, int count, int expected)
    {
        var report = ReportBuilder.Create("Inventory")
            .ReportHeader(h => h.Height(8).Label("Inventory").At(0, 0).Size(60, 6))
            .Detail(d => d.Height(8).Label("Item").At(0, 0).Size(60, 6))
            .Build();
        using var workbook = await ExportAsync(report, new ExcelExportOptions
        {
            FreezeHeader = enabled,
            FrozenRowCount = count
        });
        Assert.Equal(expected, workbook.Worksheet(1).SheetView.SplitRow);
    }

    [Theory]
    [InlineData("en-US", "\"$\"#,##0.000")]
    [InlineData("de-DE", "#,##0.000 \"€\"")]
    [InlineData("pt-BR", "\"R$\" #,##0.000")]
    public async Task Export_LocalizedValues_PreservesScalarAndEffectiveFormat(string language, string currency)
    {
        var report = ReportBuilder.Create("Orders").Language(language)
            .DataSource("Orders", new[] { new { Id = "001", Price = 2.5m, Rate = 0.125m, Date = new DateTime(2026, 5, 12) } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(10)
                .Text("{Fields.Id}").At(0, 0).Size(30, 6)
                .Text("{Fields.Price:C3}").Format("N1").At(30, 0).Size(30, 6)
                .Text("{Fields.Rate}").Format("P1").At(60, 0).Size(30, 6)
                .Text("{Fields.Date:yyyy-MM-dd}").At(90, 0).Size(30, 6))
            .Build();
        using var workbook = await ExportAsync(report);
        var sheet = workbook.Worksheet(1);
        Assert.Equal("001", sheet.Cell("A1").GetText());
        Assert.Equal(2.5m, sheet.Cell("B1").GetValue<decimal>());
        Assert.Equal(currency, sheet.Cell("B1").Style.NumberFormat.Format);
        Assert.Equal(0.125m, sheet.Cell("C1").GetValue<decimal>());
        Assert.EndsWith("%", sheet.Cell("C1").Style.NumberFormat.Format);
        Assert.Equal(new DateTime(2026, 5, 12), sheet.Cell("D1").GetDateTime());
        Assert.Equal("yyyy-mm-dd", sheet.Cell("D1").Style.NumberFormat.Format);
    }

    [Fact]
    public async Task Export_FlatTableInsideReportHeader_UsesTableRolesAndTypedPrices()
    {
        var report = ReportBuilder.Create("Sales").Language("en-US")
            .DataSource("Orders", new[] { new { Id = "001", Price = 2.50m } })
            .ReportHeader(h => h.Height(45)
                .Label("Sales").At(0, 0).Size(80, 6)
                .Tablix(t => t.DataSet("Orders")
                    .Column("Order", "Fields.Id", 1.0)
                    .Column("Price", "{Fields.Price:C2}", 1.0))
                .At(0, 10).Size(80, 30))
            .Detail(d => d.Height(0))
            .Build();
        using var workbook = await ExportAsync(report);
        var sheet = workbook.Worksheet(1);
        Assert.Equal(2, sheet.SheetView.SplitRow);
        Assert.Equal("001", sheet.Cell("A3").GetText());
        Assert.Equal(XLDataType.Number, sheet.Cell("B3").DataType);
        Assert.Equal("\"$\"#,##0.00", sheet.Cell("B3").Style.NumberFormat.Format);
    }

    private static async Task<XLWorkbook> ExportAsync(Report report, ExcelExportOptions? options = null)
    {
        var rendered = await report.PaginateAsync();
        return new XLWorkbook(new MemoryStream(new ExcelExporter(options).ExportToBytes(rendered)));
    }
}
