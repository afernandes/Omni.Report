using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Serialization;
using Reporting.Styling;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public sealed class ReceivablesOutputTests
{
    [Fact]
    public async Task Export_ReopenedDocument_PreservesNegativeOverdueBalanceAcrossOutputs()
    {
        var catalog = new ReportThemeCatalog("Demo", [Sample35_Receivables.Theme("Ocean", "1", Color.Blue)]);
        var template = Sample35_Receivables.Build(12);
        IReportSerializer[] formats = [new RepJsonSerializer(), new RepxSerializer(), new OmniJsonSerializer(), new OmniPackageSerializer()];
        foreach (var format in formats)
        {
            var definition = format.LoadFromBytes(format.SaveToBytes(template.Definition));
            Assert.Equal(template.Definition.NamedStyles, definition.NamedStyles);
            Assert.Equal(template.Definition.Detail.Elements.Last().ConditionalFormats, definition.Detail.Elements.Last().ConditionalFormats);
            var run = new Report(definition, template.DataSources).WithTheme(catalog, "Ocean", "1");
            using var stream = new MemoryStream();
            RenderedReportFile.Save(await run.PaginateAsync(), stream);
            stream.Position = 0;
            var document = RenderedReportFile.Load(stream);
            var page = Assert.Single(document.Pages);
            var texts = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(39, texts.Length);
            Assert.Equal(3, texts.Count(text => text.Style.ForeColor == Color.Red));
            Assert.Equal(Color.Red, texts[^1].Style.ForeColor);
            Assert.True(texts[^1].Style.Font.Style.HasFlag(FontStyle.Bold));
            Assert.Equal(12, page.Primitives.OfType<DrawRectanglePrimitive>().Count(r => r.Fill?.Color == Color.Blue));
            var svg = new SvgExporter().RenderPage(page).SvgMarkup;
            Assert.Matches("(?i)fill=\"(#ff0000|#f00|red)\"", svg);
            Assert.Matches("(?i)fill=\"(#0000ff|#00f|blue)\"", svg);
            Assert.Contains(texts[^1].Text, svg);
            using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(document));
            var pdfPage = pdf.GetPage(1);
            Assert.Contains(texts[^1].Text, pdfPage.Text);
            Assert.Contains(pdfPage.Paths, path =>
            {
                if (!path.IsFilled || path.FillColor is null) return false;
                var (red, green, blue) = path.FillColor.ToRGBValues();
                return red < 0.01 && green < 0.01 && blue > 0.99;
            });
            using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(document)));
            var cells = workbook.Worksheet(1).CellsUsed().Where(c => c.Style.Font.FontColor == XLColor.Red).ToArray();
            Assert.Equal(3, cells.Length);
            var overdue = Assert.Single(cells, c => c.Style.Font.Bold);
            Assert.Equal(XLColor.Blue, overdue.Style.Fill.BackgroundColor);
            Assert.Equal(XLDataType.Number, overdue.DataType);
            Assert.Equal(-125.50m, overdue.GetValue<decimal>());
            Assert.Equal(XLAlignmentHorizontalValues.Right, overdue.Style.Alignment.Horizontal);
        }
    }

    [Fact]
    public void Export_RdlStrictMode_ReportsUnsupportedRulesAndNamedStylesBeforeWriting()
    {
        var exporter = new RdlExporter { StrictMode = true };
        using var output = new MemoryStream();
        Assert.Throws<RdlMigrationException>(() => exporter.Save(Sample35_Receivables.Build().Definition, output));
        Assert.Contains(exporter.Warnings, message => message.StartsWith("RDL_STYLE_RULES", StringComparison.Ordinal));
        Assert.Contains(exporter.Warnings, message => message.StartsWith("RDL_NAMED_STYLES", StringComparison.Ordinal));
        Assert.Equal(0, output.Length);
    }
}
