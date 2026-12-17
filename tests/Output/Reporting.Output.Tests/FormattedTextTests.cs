using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Output.Tests;

public sealed class FormattedTextTests
{
    [Fact]
    public async Task Export_ReopenedFormattedDocument_PreservesTextAndPhysicalLines()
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
                        new Font("Arial", 17, FontStyle.Bold), Color.Red, Format: "0")) { Kind = TextRunKind.Expression },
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
        var reopened = RenderedReportFile.Load(stream);
        RenderedReportPlayer.Play(reopened, surface);
        Assert.NotEmpty(Assert.Single(surface.Pages).PngBytes);
        var markup = new Svg.SvgExporter().RenderPage(Assert.Single(reopened.Pages)).SvgMarkup;
        var nodes = System.Xml.Linq.XDocument.Parse(markup).Descendants()
            .Where(e => e.Name.LocalName == "text").ToArray();
        double Baseline(string word)
        {
            var node = Assert.Single(nodes, n => n.Value.Contains(word, StringComparison.Ordinal));
            return double.Parse(node.Attribute("y")!.Value.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        }
        Assert.InRange(Math.Abs(Baseline("Paid") - Baseline("1250")), 0, 0.1);
        Assert.True(Baseline("Approved") > Baseline("1250"));
    }
}
