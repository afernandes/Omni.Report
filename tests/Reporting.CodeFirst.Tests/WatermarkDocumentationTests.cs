using Reporting.Paper;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class WatermarkDocumentationTests
{
    [Fact]
    public async Task PaginateAsync_DocumentedCopyRule_AppliesToOddPagesExceptLast()
    {
        var report = ReportBuilder.Create("Invoices")
            .Parameters(p => p.Add("ShowCopy", defaultValue: true)
                .Add("CopyLabel", defaultValue: "COPY"))
            .Watermarks(marks => marks
                .Add(new NamedWatermark("Copy", new PageWatermark
                {
                    Text = new WatermarkText("COPY") { Opacity = 0.25 }
                })
                {
                    TextExpression = "Parameters.CopyLabel"
                })
                .Suppress(WatermarkPages.Last)
                .Apply("Copy", WatermarkPages.Odd, "Parameters.ShowCopy"))
            .DataSource("Rows", Enumerable.Range(1, 100).Select(id => new { Id = id }).ToArray())
            .DetailDataSet("Rows")
            .Detail(b => b.Height(12).Label("Invoice").At(0, 0).Size(40, 8))
            .Build();

        var document = await report.PaginateAsync();
        Assert.True(document.Pages.Count > 1);
        for (int i = 0; i < document.Pages.Count; i++)
        {
            var expected = i % 2 == 0 && i < document.Pages.Count - 1 ? "COPY" : null;
            Assert.Equal(expected, document.Pages[i].PageSetup.Watermark?.Text?.Value);
        }
    }
}
