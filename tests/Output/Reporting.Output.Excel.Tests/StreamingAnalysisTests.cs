using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.Layout.Tabular;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class StreamingAnalysisTests
{
    private static Report Build(IEnumerable<int> records, bool sort = false)
    {
        var builder = ReportBuilder.Create("Numbers")
            .DataSource("Rows", records.Select(n => new { Id = n }))
            .DetailDataSet("Rows")
            .Analysis("Numbers", "Rows", new AnalysisColumn("Id", "Fields.Id"));
        if (sort) builder.DetailSortBy("Fields.Id", SortDirection.Descending);
        return builder.Build();
    }

    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(true, 5, 5)]
    public async Task ExportAnalysisAsync_SourceDependencies_SelectsCorrectReadingStrategy(bool sort, int readAtFirst, int first)
    {
        int consumed = 0;
        var report = Build(Enumerable.Range(1, 5).Select(i => { consumed++; return i; }), sort);
        var progress = new List<long>();
        var exporter = new ExcelExporter(new ExcelExportOptions
        {
            OnAnalysisProgress = n =>
            {
                progress.Add(n);
                if (n == 1) Assert.Equal(readAtFirst, consumed);
            }
        });
        using var buffer = new MemoryStream();
        using var target = new AnalysisDestination(buffer);
        await exporter.ExportAnalysisAsync(report.StreamAnalysis((d, c) =>
            d == report.Definition && c.Expression == "Fields.Id"), target);
        Assert.Equal(new long[] { 1, 5 }, progress);
        Assert.Equal(5, consumed);
        buffer.Position = 0;
        using (var package = SpreadsheetDocument.Open(buffer, false))
        {
            Assert.Empty(new OpenXmlValidator().Validate(package).Select(error => error.Description));
        }
        buffer.Position = 0;
        using var book = new XLWorkbook(buffer);
        Assert.Equal(first, book.Worksheet(1).Cell("A2").GetValue<int>());
        Assert.Equal(6, book.Worksheet(1).RowsUsed().Count());
    }

    [Fact]
    public async Task ExportAnalysisAsync_CancellationAfterFirstRow_StopsReadingAndWithholdsFile()
    {
        int consumed = 0;
        var report = Build(Enumerable.Range(1, 100).Select(i => { consumed++; return i; }));
        using var cancellation = new CancellationTokenSource();
        var exporter = new ExcelExporter(new ExcelExportOptions { OnAnalysisProgress = _ => cancellation.Cancel() });
        using var output = new MemoryStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            exporter.ExportAnalysisAsync(report.StreamAnalysis((_, _) => true), output, cancellation.Token));
        Assert.Equal(1, consumed);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAnalysisAsync_DeniedColumn_DoesNotOpenSource()
    {
        var report = Build(Enumerable.Range(1, 2).Select(i => i == 1 ? throw new IOException() : i));
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new ExcelExporter().ExportAnalysisAsync(report.StreamAnalysis((_, _) => false), output));
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAnalysisAsync_FailingSource_WithholdsPartialWorkbook()
    {
        var report = Build(Enumerable.Range(1, 10).Select(i => i == 6 ? throw new IOException("Read failed.") : i));
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<IOException>(() =>
            new ExcelExporter().ExportAnalysisAsync(report.StreamAnalysis((_, _) => true), output));
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAnalysisAsync_DisconnectedDestination_PropagatesFailure()
    {
        using var output = new MemoryStream();
        using var destination = new AnalysisDestination(output, fail: true);
        var report = Build([1, 2]);
        await Assert.ThrowsAsync<IOException>(() =>
            new ExcelExporter().ExportAnalysisAsync(report.StreamAnalysis((_, _) => true), destination));
        Assert.Equal(8, output.Length);
    }

    [Fact]
    public async Task ExportAnalysisAsync_GroupedMatrix_PreservesBothSheets()
    {
        var report = Sample24_PaginatedSalesMatrix.Build(true);
        using var output = new MemoryStream();
        await new ExcelExporter().ExportAnalysisAsync(report.StreamAnalysis((_, _) => true), output);
        output.Position = 0;
        using var book = new XLWorkbook(output);
        Assert.Equal(new[] { "North", "South" }, book.Worksheets.Select(sheet => sheet.Name));
        Assert.All(book.Worksheets, sheet => Assert.Equal(49, sheet.RowsUsed().Count()));
    }

    [Fact]
    public async Task ExportAnalysisAsync_ExcessPrecision_PreservesTextAndReportsColumnCount()
    {
        var warnings = new List<ExportWarning>();
        var exporter = new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add });
        var table = new AnalysisTable("Values", "en-US", ["Amount"], [null],
            [[1234567890123456L], [12345678901234.56m], [1.25m]]);
        using var output = new MemoryStream();
        await exporter.ExportAnalysisAsync(table, output);
        var warning = Assert.Single(warnings);
        Assert.Equal("number-preserved-as-text", warning.Code);
        Assert.Equal(2, warning.Count);
        output.Position = 0;
        using var book = new XLWorkbook(output);
        Assert.Equal("12345678901234.56", book.Worksheet(1).Cell("A3").GetText());
        Assert.Equal(1.25m, book.Worksheet(1).Cell("A4").GetValue<decimal>());
    }

    [Fact]
    public async Task ExportAnalysisAsync_TooManyColumns_RejectsBeforeReadingRows()
    {
        var table = new AnalysisTable("Wide", "en-US", Enumerable.Repeat("Name", 16385).ToArray(),
            new string?[16385], []);
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentException>(() => new ExcelExporter().ExportAnalysisAsync(table, output));
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAnalysisAsync_RowLimit_ReservesHeaderAndRejectsOverflow()
    {
        long written = 0;
        var exporter = new ExcelExporter(new ExcelExportOptions { OnAnalysisProgress = n => written = n });
        using var output = new MemoryStream();
        int attempts = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => exporter.ExportAnalysisAsync((sink, _) =>
        {
            sink.Start(new AnalysisTable("Rows", "en-US", ["Value"], [null], []));
            object?[] row = [null];
            for (int i = 0; i < 1048576; i++)
            {
                attempts++;
                sink.WriteRow(row);
            }
            return Task.CompletedTask;
        }, output));
        Assert.Equal(1048576, attempts);
        Assert.Equal(1044480, written);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAnalysisAsync_ExcessiveText_RejectsWithoutTruncation()
    {
        var table = new AnalysisTable("Text", "en-US", ["Label"], [null], [[new string('x', 32768)]]);
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ExcelExporter().ExportAnalysisAsync(table, output));
        Assert.Equal(0, output.Length);
    }
}
