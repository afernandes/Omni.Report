using ClosedXML.Excel;
using FluentAssertions;
using Reporting.Output;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class SalesMatrixExcelTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_SalesMatrix_PreservesNumericValuesUnderTheirMeasureAndPeriod(bool narrow)
    {
        var rendered = await Sample20_SalesMatrix.Build(narrow).PaginateAsync();
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(rendered)));
        var sheet = workbook.Worksheet(1);
        var headers = sheet.CellsUsed().Where(c => c.GetString() == "Units").OrderBy(c => c.Address.RowNumber)
            .ThenBy(c => c.Address.ColumnNumber).ToArray();
        headers.Should().HaveCount(3);
        Assert.Equal(2, sheet.SheetView.SplitRow);
        Assert.Equal("\"R$\" #,##0.00", headers[0].CellBelow().CellRight().Style.NumberFormat.Format);
        headers.Select(c => c.Address.RowNumber).Distinct().Should().HaveCount(narrow ? 3 : 1);
        string[] periods = ["Jan", "Feb", "Total"];
        string[] stores = ["Central", "North", "Total"];
        decimal[][] expected = [[7, 58.01m, 2, 20, 9, 78.01m], [1, 9.99m, 0, 0, 1, 9.99m], [8, 68, 2, 20, 10, 88]];
        for (int i = 0; i < headers.Length; i++)
        {
            var header = headers[i];
            header.CellAbove().GetString().Should().Be(periods[i]);
            header.CellRight().GetString().Should().Be("Revenue");
            for (int row = 0; row < stores.Length; row++)
            {
                var units = header.CellBelow(row + 1);
                sheet.Row(units.Address.RowNumber).FirstCellUsed()!.GetString().Should().Be(stores[row]);
                units.DataType.Should().Be(XLDataType.Number);
                units.GetValue<decimal>().Should().Be(expected[row][2 * i]);
                units.CellRight().DataType.Should().Be(XLDataType.Number);
                units.CellRight().GetValue<decimal>().Should().Be(expected[row][2 * i + 1]);
            }
        }
    }
}
