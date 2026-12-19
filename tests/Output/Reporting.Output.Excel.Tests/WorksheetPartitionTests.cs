using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.Layout.Tabular;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class WorksheetPartitionTests
{
    [Fact]
    public async Task Export_PagedLayout_MatchesIndividualPageExports()
    {
        var rendered = await Sample24_PaginatedSalesMatrix.Build(true).PaginateAsync();
        Assert.True(rendered.PageCount > 1);
        var exporter = new ExcelExporter(new ExcelExportOptions { SheetPerPage = true });
        using var output = new MemoryStream(exporter.ExportToBytes(rendered));
        using var workbook = new XLWorkbook(output);
        Assert.Equal(rendered.PageCount, workbook.Worksheets.Count);
        for (int i = 0; i < rendered.PageCount; i++)
        {
            var sheet = workbook.Worksheet(i + 1);
            Assert.Equal($"Page {i + 1}", sheet.Name);
            Assert.Empty(sheet.PageSetup.RowBreaks);
            var page = rendered with { Pages = new([rendered.Pages[i]]) };
            using var single = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(page)));
            Assert.Equal(single.Worksheet(1).CellsUsed().Select(c => c.GetString()), sheet.CellsUsed().Select(c => c.GetString()));
        }
        var limited = new ExcelExporter(new ExcelExportOptions { SheetPerPage = true, MaxWorksheets = 1 });
        Assert.Throws<InvalidOperationException>(() => limited.ExportToBytes(rendered));
    }

    [Fact]
    public async Task ExportAnalysisAsync_GroupedSales_ReconcilesEveryCustomerWithConsolidatedTotal()
    {
        var report = Sample01_VendasPorCliente.Build();
        var definition = report.Definition with { Analysis = report.Definition.Analysis! with { GroupColumn = 0 } };
        var grouped = await new Report(definition, report.DataSources).ProjectAsync((_, _) => true);
        using var workbook = await Export(grouped);
        Assert.Equal(4, workbook.Worksheets.Count);
        Assert.Equal(10, workbook.Worksheets.Sum(s => s.RowsUsed().Count() - 1));
        Assert.Equal(337.70m, workbook.Worksheets.Sum(s => s.RowsUsed().Skip(1).Sum(row => row.Cell(5).GetValue<decimal>())));
        foreach (var sheet in workbook.Worksheets)
        {
            Assert.True(sheet.AutoFilter.IsEnabled);
            Assert.Equal(1, sheet.SheetView.SplitRow);
            Assert.All(sheet.RowsUsed().Skip(1), row => Assert.Equal(sheet.Name, row.Cell(1).GetString()));
        }
    }

    [Fact]
    public async Task ExportAnalysisAsync_CollidingNames_KeepsOriginalKeysAndEnforcesLimit()
    {
        string prefix = new('A', 30);
        string?[] keys = ["A/B", "A:B", "a_b", null, "", "History", prefix + "😀X", prefix + "😀Y", "A/B"];
        var source = new AnalysisTable("Groups", "en-US", ["Key", "Row"], [null, null],
            keys.Select((key, index) => (IReadOnlyList<object?>)new object?[] { key, index }).ToArray())
        { GroupColumn = 0 };
        using var workbook = await Export(source);
        Assert.Equal(8, workbook.Worksheets.Count);
        Assert.Equal(3, workbook.Worksheet("A_B").RowsUsed().Count());
        Assert.Equal("A:B", workbook.Worksheet("A_B (2)").Cell("A2").GetString());
        Assert.All(workbook.Worksheets, sheet => Assert.InRange(sheet.Name.Length, 1, 31));
        using var output = new MemoryStream();
        var limited = new ExcelExporter(new ExcelExportOptions { MaxWorksheets = 2 });
        await Assert.ThrowsAsync<InvalidOperationException>(() => limited.ExportAnalysisAsync(source, output));
        Assert.Equal(0, output.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProjectAsync_WideMatrix_IgnoresHorizontalTilesAndTotals(bool rectangular)
    {
        async Task<AnalysisTable> Project(bool narrow)
        {
            var report = Sample20_SalesMatrix.Build(narrow);
            var definition = report.Definition with { Analysis = report.Definition.Analysis! with { Rectangular = rectangular } };
            return await new Report(definition, report.DataSources).ProjectAsync((_, _) => true);
        }
        var table = await Project(false);
        var tiled = await Project(true);
        Assert.Equal(table.Headers, tiled.Headers);
        Assert.Equal(table.Rows.SelectMany(row => row), tiled.Rows.SelectMany(row => row));
        using var workbook = await Export(tiled);
        var sheet = workbook.Worksheet(1);
        Assert.Equal(rectangular ? 3 : 4, sheet.RowsUsed().Count());
        Assert.Equal(rectangular ? 5 : 4, sheet.ColumnsUsed().Count());
        Assert.Equal(88m, sheet.RowsUsed().Skip(1).Sum(row => row.Cell(rectangular ? 3 : 4).GetValue<decimal>()
            + (rectangular && !row.Cell(5).IsEmpty() ? row.Cell(5).GetValue<decimal>() : 0m)));
        if (rectangular) Assert.True(sheet.Cell("E3").IsEmpty());
    }

    [Fact]
    public async Task ProjectAsync_MultipleRegions_SelectsOnlyTheDeclaredMatrix()
    {
        var report = Sample24_PaginatedSalesMatrix.Build(true);
        var table = await report.ProjectAsync((_, _) => true);
        Assert.Equal(96, table.Rows.Count);
        Assert.Equal(96, table.Rows.Select(row => (row[0], row[1], row[2])).Distinct().Count());
        Assert.All(table.Rows, row => Assert.Equal(1m, row[4]));
        using var workbook = await Export(table);
        Assert.Equal(new[] { "North", "South" }, workbook.Worksheets.Select(s => s.Name));
        var region = MatrixAnalysis.Resolve(report.Definition, "consolidated");
        var consolidated = new Report(report.Definition with { Analysis = region.Project("All", false) }, report.DataSources);
        var totals = await consolidated.ProjectAsync((_, _) => true);
        Assert.Equal(48, totals.Rows.Count);
        Assert.All(totals.Rows, row => Assert.Equal(2m, row[3]));
        Assert.Equal(table.Rows.Sum(row => (decimal)row[3]!), totals.Rows.Sum(row => (decimal)row[2]!));
        var stale = new Report(report.Definition with { Analysis = report.Definition.Analysis! with { MatrixId = "missing" } }, report.DataSources);
        await Assert.ThrowsAsync<InvalidOperationException>(() => stale.ProjectAsync((_, _) => true));
    }

    [Fact]
    public async Task ProjectAsync_ReportHeaderMatrix_ProducesAllEighteenProductsOnce()
    {
        var table = await Sample19_CrosstabLargo.Build().ProjectAsync((_, _) => true);
        Assert.Equal(19, table.Headers.Count);
        Assert.Equal(12, table.Rows.Count);
        using var workbook = await Export(table);
        Assert.Equal(19, workbook.Worksheet(1).ColumnsUsed().Count());
    }

    private static async Task<XLWorkbook> Export(AnalysisTable table)
    {
        using var stream = new MemoryStream();
        await new ExcelExporter().ExportAnalysisAsync(table, stream);
        return new XLWorkbook(new MemoryStream(stream.ToArray()));
    }
}
