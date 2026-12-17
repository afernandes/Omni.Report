using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Elements;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class FormattedTextTests
{
    [Fact]
    public async Task Export_FormattedCells_KeepsOneColumnTypedAmountsAndSafeText()
    {
        var report = await ReportBuilder.Create("Invoice")
            .DataSource("Orders", new[] { new { Amount = 12.50m } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(40)
                .Text(t => t.Literal("=North", r => r.Bold())
                    .Literal("wind", r => r.Italic().Color(Styling.Color.Red).Action(ElementAction.ToUrl("https://example.org")))
                    .Literal("\nPaid"))
                .At(0, 0).Size(90, 16)
                .Text(t => t.Expression("Fields.Amount", r => r.Bold().Format("C2")))
                .At(0, 18).Size(90, 8)
                .Text(t => t.Literal("Details", r => r.Action(ElementAction.ToUrl("https://example.org/orders"))))
                .At(0, 28).Size(90, 8))
            .Build().PaginateAsync();

        var warnings = new List<ExportWarning>();
        using var stream = new MemoryStream(new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add }).ExportToBytes(report));
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        Assert.Single(sheet.ColumnsUsed());
        var cell = sheet.Cell("A1");
        Assert.False(cell.HasFormula);
        Assert.Equal("=Northwind\nPaid", cell.GetString().ReplaceLineEndings("\n"));
        var runs = cell.GetRichText().ToArray();
        Assert.True(runs[0].Bold);
        Assert.True(runs[1].Italic);
        Assert.Equal(XLColor.Red.Color.ToArgb(), runs[1].FontColor.Color.ToArgb());
        Assert.False(cell.HasHyperlink);
        Assert.Contains(warnings, w => w.Code == "mixed-cell-links");
        Assert.Equal(XLDataType.Number, sheet.Cell("A2").DataType);
        Assert.Equal(12.50m, sheet.Cell("A2").GetValue<decimal>());
        Assert.True(sheet.Cell("A2").Style.Font.Bold);
        Assert.Equal("https://example.org/orders", sheet.Cell("A3").GetHyperlink().ExternalAddress.AbsoluteUri);
    }

    [Fact]
    public async Task Export_RepeatedAndConditionalFonts_PreservesEachRunAndRowTarget()
    {
        var report = await ReportBuilder.Create("Orders")
            .DataSource("Orders", new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(16).Text(t => t
                .Literal("Order ", r => r.Bold().Italic().Underline().Strikeout())
                .Expression("Fields.Id", r => r.Bind("Style.ForeColor", "IIf(Fields.Id = 2, 'Red', 'Blue')")))
                .At(0, 0).Size(70, 12)
                .Text(t => t.Template("Open {Fields.Id}", r => r.Bold()
                    .Action(ElementAction.ToUrl("https://example.org/{Fields.Id}"))))
                .At(80, 0).Size(60, 12))
            .Build().PaginateAsync();

        using var stream = new MemoryStream(new ExcelExporter().ExportToBytes(report));
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        for (int row = 1; row <= 3; row++)
        {
            var cell = sheet.Cell(row, 1);
            Assert.Equal($"Order {row}", cell.GetString());
            var runs = cell.GetRichText().ToArray();
            Assert.Equal(2, runs.Length);
            Assert.True(runs[0].Bold);
            Assert.True(runs[0].Italic);
            Assert.True(runs[0].Strikethrough);
            Assert.Equal(XLFontUnderlineValues.Single, runs[0].Underline);
            Assert.False(runs[1].Bold);
            var expected = row == 2 ? XLColor.Red : XLColor.Blue;
            Assert.Equal(expected.Color.ToArgb(), runs[1].FontColor.Color.ToArgb());
            Assert.Equal($"https://example.org/{row}", sheet.Cell(row, 2).GetHyperlink().ExternalAddress.AbsoluteUri);
        }
    }
}
