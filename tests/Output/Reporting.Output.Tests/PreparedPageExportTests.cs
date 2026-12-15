using System.Text.Json;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Output.Csv;
using Reporting.Output.Json;
using Xunit;

namespace Reporting.Output.Tests;

public sealed class PreparedPageExportTests
{
    private static Task<PreparedReport> PrepareAsync(string? directory = null)
    {
        var report = ReportBuilder.Create("Orders").Page(p => p.A4().Margins(15))
            .DataSource("Orders", Enumerable.Range(1, 8).Select(id => new { Id = id }))
            .DetailDataSet("Orders")
            .Detail(d => d.Height(180).Text("{Fields.Id}").At(0, 0).Size(30, 5)).Build();
        return new ReportPaginator().PrepareAsync(new() { Definition = report.Definition, DataSources = report.DataSources },
            new() { TemporaryDirectory = directory });
    }

    [Fact]
    public async Task ExportAsync_StoredDocumentWithoutPaginator_ExportsSelectionAndReleasesReader()
    {
        var pages = Enumerable.Range(1, 4).Select(number => new RenderedPage(number, PhysicalPageSetup.A4Portrait, new()));
        var report = new RenderedReport("Stored", new(pages));
        var source = new StoredPageSource(report);
        var exporter = new JsonExporter();
        var range = new PageRange(2, 3);
        using var expected = new MemoryStream();
        using var actual = new MemoryStream();

        await exporter.ExportAsync(report, expected, range);
        await exporter.ExportAsync(source, actual, range);

        actual.ToArray().Should().Equal(expected.ToArray());
        source.LastReader!.Reads.Should().Equal(0, 1);
        source.LastReader.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task ExportAsync_DisposedSourceWithRange_RejectsBeforeWriting()
    {
        var prepared = await PrepareAsync();
        prepared.Dispose();
        using var stream = new MemoryStream();
        var action = () => new JsonExporter().ExportAsync(prepared, stream, new PageRange(1, 1));

        await action.Should().ThrowAsync<ObjectDisposedException>();
        stream.Length.Should().Be(0);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ExportAsync_PreparedSelection_MatchesMaterializedJsonBytes(bool textsOnly, bool indented)
    {
        using var prepared = await PrepareAsync();
        var exporter = new JsonExporter(new() { TextsOnly = textsOnly, Indented = indented, Unit = JsonUnit.Points });
        var range = new PageRange(2, 5);
        using var expected = new MemoryStream();
        await exporter.ExportAsync(prepared.ToRenderedReport(), expected, range);
        using var actual = new ExportTestStream { OnWrite = prepared.Dispose };

        await exporter.ExportAsync(prepared, actual, range);

        prepared.PageCount.Should().Be(0);
        actual.Buffer.ToArray().Should().Equal(expected.ToArray());
        actual.CanWrite.Should().BeTrue();
    }

    [Fact]
    public async Task ExportAsync_TwoPassReportRange_PreservesOriginalPageNumbersAndFullReportTotal()
    {
        var report = ReportBuilder.Create("Ledger").Page(p => p.A4().Margins(15))
            .DataSource("Entries", Enumerable.Range(1, 5).Select(id => new { Id = id }))
            .DetailDataSet("Entries")
            .Detail(d => d.Height(180).Text("{Fields.Id}").At(0, 0).Size(30, 5))
            .PageFooter(f => f.Height(8).Text("{Page.Number}/{Page.Total}").At(0, 0).Size(30, 5)).Build();
        var rendered = await report.PaginateAsync();
        using var prepared = await new ReportPaginator().PrepareAsync(new() { Definition = report.Definition, DataSources = report.DataSources });
        var exporter = new JsonExporter(new() { TextsOnly = true });
        var range = new PageRange(3, 4);
        using var expected = new MemoryStream();
        using var actual = new MemoryStream();

        await exporter.ExportAsync(rendered, expected, range);
        await exporter.ExportAsync(prepared, actual, range);

        actual.ToArray().Should().Equal(expected.ToArray());
        using var json = JsonDocument.Parse(actual.ToArray());
        json.RootElement.GetProperty("pageCount").GetInt32().Should().Be(2);
        var pages = json.RootElement.GetProperty("pages").EnumerateArray().ToArray();
        pages.Select(page => page.GetProperty("pageNumber").GetInt32()).Should().Equal(3, 4);
        pages.Select(page => page.GetProperty("texts").EnumerateArray().Last().GetProperty("text").GetString())
            .Should().Equal("3/5", "4/5");
    }

    [Fact]
    public async Task ExportAsync_ExistingExporter_ReceivesOnlyRequestedPages()
    {
        using var prepared = await PrepareAsync();
        var range = new PageRange(3, 5);
        var exporter = new CsvExporter();
        using var actual = new MemoryStream();
        using var expected = new MemoryStream();

        await exporter.ExportAsync(prepared.ToRenderedReport(), expected, range);
        await exporter.ExportAsync(prepared, actual, range);

        actual.ToArray().Should().Equal(expected.ToArray());
        actual.Length.Should().BePositive();
    }

    [Fact]
    public async Task ExportPagesAsync_CancelOnFirstWrite_ReadsOnlyFirstPage()
    {
        using var prepared = await PrepareAsync();
        using var reader = prepared.OpenPages();
        var pages = new ObservedPages(reader);
        using var cancellation = new CancellationTokenSource();
        using var output = new ExportTestStream { OnWrite = cancellation.Cancel };

        var action = () => new JsonExporter().ExportPagesAsync(prepared.Name, pages, output, cancellation.Token);

        await action.Should().ThrowAsync<OperationCanceledException>();
        pages.Reads.Should().Equal(0);
        output.Buffer.Length.Should().BePositive();
        output.CanWrite.Should().BeTrue();
    }

    [Fact]
    public async Task ExportAsync_DestinationFailsAfterPreviewCloses_ReleasesTemporaryFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var prepared = await PrepareAsync(directory.FullName);
            using var output = new ExportTestStream { OnWrite = prepared.Dispose, FailWrites = true };
            var action = () => new JsonExporter().ExportAsync(prepared, output);

            await action.Should().ThrowAsync<IOException>();

            directory.EnumerateFiles().Should().BeEmpty();
            output.CanWrite.Should().BeTrue();
        }
        finally
        {
            directory.Delete();
        }
    }
}
