using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout;
using Xunit;

namespace Reporting.Printing.EscPos.Tests;

public sealed class PreparedPrintTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PrintPreparedAsync_SelectedPagesAndCopies_MatchMaterializedTransportBytes(bool collate)
    {
        var report = ReportBuilder.Create("Orders").Page(p => p.A4().Margins(15))
            .DataSource("Orders", Enumerable.Range(1, 4).Select(id => new { Id = id }))
            .DetailDataSet("Orders")
            .Detail(d => d.Height(180).Text("{Fields.Id}").At(0, 0).Size(30, 6)).Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new()
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
        var selected = new RenderedReport(prepared.Name, new([prepared.GetPage(0), prepared.GetPage(3)]));
        var options = new PrintOptions("esc-pos") { Copies = 2, Collate = collate };
        using var expected = new MemoryStream();
        using var actual = new MemoryStream();
        await using var expectedTransport = new StreamEscPosTransport(expected);
        await using var actualTransport = new StreamEscPosTransport(actual);
        var device = new EscPosPrinterOptions { ForcedDotWidth = 208 };
        var reference = await new EscPosPrinter(expectedTransport, device).PrintAsync(selected, options);
        var result = await new EscPosPrinter(actualTransport, device).PrintPreparedAsync(prepared, options, [0, 3]);

        reference.Succeeded.Should().BeTrue();
        result.Succeeded.Should().BeTrue();
        result.PagesPrinted.Should().Be(4);
        actual.ToArray().Should().Equal(expected.ToArray());
    }
}
