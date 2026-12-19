using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Samples.CodeFirst.Data;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class AnalysisExportTests
{
    [Fact]
    public async Task ExportAnalysisAsync_SalesReport_ContainsOnlyOrderedDetailsAndMatchesGrandTotal()
    {
        var sales = SampleData.Vendas().ToArray();
        var report = Sample01_VendasPorCliente.Build(sales);
        var table = await report.ProjectAsync((definition, column) =>
            definition.Analysis?.DataSetName == "Vendas" && column.Expression != "Fields.DataVenda");
        using var output = new MemoryStream();
        IAnalysisExporter exporter = new ExcelExporter();
        await exporter.ExportAnalysisAsync(table, output);
        output.Position = 0;
        using var workbook = new XLWorkbook(output);
        var sheet = workbook.Worksheet(1);
        Assert.Equal(1, sheet.SheetView.SplitRow);
        Assert.True(sheet.AutoFilter.IsEnabled);
        Assert.Empty(sheet.MergedRanges);
        Assert.Equal(sales.Length + 1, sheet.RowsUsed().Count());
        Assert.Equal(new[] { "Cliente", "Produto", "Quantidade", "Preço unitário", "Total" },
            sheet.Row(1).CellsUsed().Select(c => c.GetString()));
        Assert.Equal(sales.Select(s => s.Cliente), sheet.RowsUsed().Skip(1).Select(r => r.Cell(1).GetText()));
        Assert.Equal(sales.Sum(s => s.Total), sheet.RowsUsed().Skip(1).Sum(row => row.Cell(5).GetValue<decimal>()));
        Assert.Equal("\"R$\" #,##0.00", sheet.Cell("D2").Style.NumberFormat.Format);
    }

    [Fact]
    public async Task ProjectAsync_FilteredAndSortedRows_UsesParametersCalculationsAndVisibility()
    {
        var report = ReportBuilder.Create("Items")
            .Parameters(p => p.Add<int>("Minimum", defaultValue: 1))
            .DataSource("Items", new[] { 1, 3, 5, 2, 4 }.Select(id => new { Id = id }))
            .CalculatedField("Amount", "Fields.Id * 2", typeof(decimal))
            .DataSourceFilter("Fields.Id < 5")
            .DetailDataSet("Items").DetailFilter("Fields.Id >= Parameters.Minimum")
            .DetailSortBy("Fields.Id", SortDirection.Descending)
            .Detail(d => d.Height(8).Band.Visible("Fields.Id <> 3").Label("Detail"))
            .Analysis("Values", "Items", new AnalysisColumn("Value", "Fields.Amount + Parameters.Minimum"))
            .Build();
        var table = await report.ProjectAsync((_, _) => true, new Dictionary<string, object?> { ["Minimum"] = 2 });
        Assert.Equal(new[] { 10m, 6m }, table.Rows.Select(r => Convert.ToDecimal(r[0])));
    }

    [Theory]
    [InlineData("=1+2")]
    [InlineData("+123")]
    [InlineData("-123")]
    [InlineData("@SUM(A1)")]
    public async Task ExportAnalysisAsync_TypedRows_PreservesIdentifiersDatesBlanksAndLiteralText(string label)
    {
        var report = ReportBuilder.Create("Records")
            .DataSource("Rows", new[] { new { Id = "001", Label = label, Price = (decimal?)null,
                Active = true, Day = new DateTime(2026, 5, 1), Code = 1234567890123456789L } })
            .DetailDataSet("Rows")
            .Analysis("Rows", "Rows",
                new AnalysisColumn("Id", "Fields.Id"), new AnalysisColumn("Id", "Fields.Label"),
                new AnalysisColumn("Price", "Fields.Price"), new AnalysisColumn("Active", "Fields.Active"),
                new AnalysisColumn("Day", "Fields.Day", AnalysisValueType.DateTime, "yyyy-MM-dd"),
                new AnalysisColumn("Code", "Fields.Code")).Build();
        var table = await report.ProjectAsync((_, _) => true);
        using var output = new MemoryStream();
        await new ExcelExporter(new ExcelExportOptions { EmitFormulas = true }).ExportAnalysisAsync(table, output);
        output.Position = 0;
        using var workbook = new XLWorkbook(output);
        var sheet = workbook.Worksheet(1);
        Assert.Equal("Id (2)", sheet.Cell("B1").GetText());
        Assert.Equal("001", sheet.Cell("A2").GetText());
        Assert.Equal(label, sheet.Cell("B2").GetText());
        Assert.False(sheet.Cell("B2").HasFormula);
        Assert.True(sheet.Cell("C2").IsEmpty());
        Assert.True(sheet.Cell("D2").GetBoolean());
        Assert.Equal(new DateTime(2026, 5, 1), sheet.Cell("E2").GetDateTime());
        Assert.Equal("1234567890123456789", sheet.Cell("F2").GetText());
    }

    [Fact]
    public async Task ExportAnalysisAsync_EmptySource_ProducesFilterableHeadersOnly()
    {
        var report = Sample01_VendasPorCliente.Build([]);
        var table = await report.ProjectAsync((_, _) => true);
        Assert.Empty(table.Rows);
        using var stream = new MemoryStream();
        await new ExcelExporter().ExportAnalysisAsync(table, stream);
        stream.Position = 0;
        using var workbook = new XLWorkbook(stream);
        Assert.Single(workbook.Worksheet(1).RowsUsed());
        Assert.True(workbook.Worksheet(1).AutoFilter.IsEnabled);
    }

    [Fact]
    public async Task ProjectAsync_LimitedPreview_RequiresExplicitFullExecution()
    {
        var report = Sample01_VendasPorCliente.Build();
        var preview = new PreviewDataSession(1);
        var sample = new Report(report.Definition, preview.Wrap(report.DataSources));
        await Assert.ThrowsAsync<InvalidOperationException>(() => sample.ProjectAsync((_, _) => true));
        Assert.Empty(preview.Counts);
    }

    [Fact]
    public async Task ProjectAsync_DeniedColumnOrMissingSource_DoesNotReadOrFallback()
    {
        var report = Sample01_VendasPorCliente.Build();
        var session = new PreviewDataSession(null);
        var tracked = new Report(report.Definition, session.Wrap(report.DataSources));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            tracked.ProjectAsync((_, c) => c.Expression != "Fields.Total"));
        Assert.Empty(session.Counts);
        var unbound = new Report(report.Definition, new DataSourceRegistry());
        await Assert.ThrowsAsync<InvalidOperationException>(() => unbound.ProjectAsync((_, _) => true));
    }

    [Theory]
    [InlineData("Page.Number")]
    [InlineData("ReportItems.Price")]
    [InlineData("Fields.Unknown")]
    [InlineData("Parameters.Unknown")]
    [InlineData("Variables.Unknown")]
    [InlineData("Sum(Fields.Total, 'Page')")]
    public async Task ProjectAsync_UnavailableExpression_RejectsProjection(string expression)
    {
        var report = ReportBuilder.Create("Records").DataSource("Rows", new[] { new { Total = 1m } })
            .DetailDataSet("Rows").Analysis("Rows", "Rows", new AnalysisColumn("Value", expression)).Build();
        await Assert.ThrowsAsync<InvalidOperationException>(() => report.ProjectAsync((_, _) => true));
    }
}
