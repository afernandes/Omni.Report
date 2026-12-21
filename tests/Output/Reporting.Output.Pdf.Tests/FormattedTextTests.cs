using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class FormattedTextTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public async Task Export_QuarterTurns_PlacesLinkOverFormattedRun(int angle)
    {
        using var surface = new SkiaRenderingContext();
        var source = ReportBuilder.Create("Labels").Detail(d => d.Height(80)
            .Text(t => t.Literal("Open ").Literal("Catalog", r => r.Bold()
                .Action(ElementAction.ToUrl("https://example.org/catalog"))))
            .Bounds(5, 5, 40, 70).Center().AlignMiddle().Angle(angle)).Build();
        var report = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = source.Definition,
            DataSources = source.DataSources,
            Measurer = surface
        });
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(report));
        var page = pdf.GetPage(1);
        Assert.Contains("Catalog", page.Text);
        var link = Assert.Single(page.GetHyperlinks());
        Assert.Equal("https://example.org/catalog", link.Uri);
        // PdfPig sorts annotation letters in page coordinates, independently of the text matrix.
        var mapped = link.Text.Replace(" ", "");
        Assert.Equal("Catalog", angle is 180 or 270 ? new string(mapped.Reverse().ToArray()) : mapped);
    }

    [Fact]
    public async Task Export_BreakableText_RepeatsPageBandsAndPreservesEveryRecord()
    {
        var source = ReportBuilder.Create("Continuity")
            .PageHeader(b => b.Height(10).Text("Report header").At(0, 0).Size(100, 8))
            .PageFooter(b => b.Height(10).Text("Report footer").At(0, 0).Size(100, 8))
            .Detail(d => d.Height(7).Text(t =>
            {
                t.Literal("North", r => r.Bold()).Literal("wind", r => r.Italic());
                for (int i = 1; i <= 120; i++)
                {
                    t.Literal($"\nRecord {i:000}").Literal(" confirmed", r => r.Bold());
                }
            }).At(0, 0).Size(130, 7).FontSize(16).ElementCanGrow().ElementCanBreak())
            .Build();
        var document = await source.PaginateAsync();
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(document));
        Assert.True(pdf.NumberOfPages >= 3);
        Assert.Equal(document.PageCount, pdf.NumberOfPages);
        var values = new System.Text.StringBuilder();
        foreach (var page in pdf.GetPages())
        {
            Assert.Contains("Report header", page.Text);
            Assert.Contains("Report footer", page.Text);
            values.Append(page.Text.Replace("Report header", "").Replace("Report footer", ""));
        }
        Assert.Equal("Northwind" + string.Concat(Enumerable.Range(1, 120).Select(i => $"Record {i:000} confirmed")),
            values.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_ReopenedFormattedDocument_PreservesTextAndPhysicalLines(bool indexed)
    {
        var report = ReportBuilder.Create("Receipt")
            .DataSource("Orders", new[] { new { Total = 1250m } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(5).Element(new TextBoxElement
            {
                CanGrow = true,
                Expression = "",
                TextRuns = new([
                    new TextRun("Paid ") { Kind = TextRunKind.Literal },
                    new TextRun("Fields.Total", new Style(
                        new Font("Arial", 17, FontStyle.Bold), Color.Red, Format: "0"), ElementAction.ToUrl("https://example.org/orders")) { Kind = TextRunKind.Expression },
                    new TextRun("\nApproved") { Kind = TextRunKind.Literal }
                ])
            }).At(0, 0).Size(120, 5))
            .Build();
        using var surface = new SkiaRenderingContext();
        var original = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Measurer = surface
        });
        using var stream = new MemoryStream();
        RenderedReportFile.Save(original, stream);
        stream.Position = 0;
        using var output = new MemoryStream();
        var exporter = new SkiaPdfExporter();
        if (indexed)
        {
            using var source = RenderedReportFile.OpenPackage(stream, new() { MaxMaterializedBytes = 1 });
            await exporter.ExportAsync(source, output);
        }
        else
        {
            var reopened = RenderedReportFile.Load(stream);
            RenderedReportPlayer.Play(reopened, surface);
            Assert.NotEmpty(Assert.Single(surface.Pages).PngBytes);
            exporter.Export(reopened, output);
        }
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(output.ToArray());
        var page = pdf.GetPage(1);
        var link = Assert.Single(page.GetHyperlinks());
        Assert.Equal("https://example.org/orders", link.Uri);
        Assert.Equal("1250", link.Text.Trim());
        Assert.Contains("1250", page.Text);
        Assert.Contains("Paid", page.Text);
        Assert.Contains("Approved", page.Text);
        var amount = page.Letters.First(l => l.Value == "1");
        var next = page.Letters.First(l => l.Value == "A");
        var label = page.Letters.First(l => l.Value == "P");
        Assert.InRange(Math.Abs(label.StartBaseLine.Y - amount.StartBaseLine.Y), 0, 0.1);
        Assert.True(amount.StartBaseLine.Y > next.StartBaseLine.Y);
        Assert.True(amount.FontSize > next.FontSize);
    }
}
