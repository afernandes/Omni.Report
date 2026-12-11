using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Output;
using Reporting.Styling;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class BandBackgroundTests
{
    [Fact]
    public async Task Export_ExplicitBackground_PaintsEmptyCellsAndPreservesElementOverrides()
    {
        var report = ReportBuilder.Create("Stock")
            .ReportHeader(b => b.Label("Name").Bounds(0, 0, 12, 5)
                .Label("Reserved").Bounds(20, 0, 12, 5))
            .Detail(b => b.Height(8).Band.BackgroundColor(Color.Blue)
                .Label("Pen").Bounds(0, 0, 12, 5).BackgroundColor(Color.Red))
            .Build();
        var rendered = await report.PaginateAsync();
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(rendered)));
        var sheet = workbook.Worksheet(1);
        Assert.Equal(XLColor.Red, sheet.Cell("A2").Style.Fill.BackgroundColor);
        Assert.True(sheet.Cell("B2").IsEmpty());
        Assert.Equal(XLColor.Blue, sheet.Cell("B2").Style.Fill.BackgroundColor);
    }
}
