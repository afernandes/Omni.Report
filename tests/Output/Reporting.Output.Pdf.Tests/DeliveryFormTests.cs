using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class DeliveryFormTests
{
    [Fact]
    public async Task Record_DeliveryNotes_MatchesPhysicalFieldsAfterReopening()
    {
        using var metrics = new SkiaRenderingContext();
        var canvas = Sample43_DeliveryForms.Record(metrics);
        var report = await Sample43_DeliveryForms.Build().PaginateAsync();
        Assert.Equal(2, report.PageCount);
        Assert.Equal(report.PageCount, canvas.PageCount);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(canvas, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        using var pages = package.OpenPages([1, 0]);
        foreach (var page in pages)
        {
            var expected = report.Pages[page.PageNumber - 1];
            Assert.Equal(expected.PageSetup.Form, page.PageSetup.Form);
            Assert.Equal(expected.PageSetup.Margins, page.PageSetup.Margins);
            Assert.Equal(expected.PageSetup.Watermark, page.PageSetup.Watermark);
            var fields = expected.Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(5, fields.Length);
            var actual = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(fields.Select(t => t.Text), actual.Select(t => t.Text));
            foreach (var (left, right) in fields.Zip(actual))
            {
                Assert.InRange(Math.Abs(left.Bounds.X.ToMm() - right.Bounds.X.ToMm()), 0, 0.1);
                Assert.InRange(Math.Abs(left.Bounds.Y.ToMm() - right.Bounds.Y.ToMm()), 0, 0.1);
            }
        }

        foreach (var source in new[] { report, canvas })
        {
            using var digital = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(source));
            var options = new PdfExportOptions().ForPrinting(PaperMode.PreprintedPaper);
            using var print = PdfDocument.Open(new SkiaPdfExporter(options).ExportToBytes(source));
            for (int n = 1; n <= 2; n++)
            {
                var sheet = digital.GetPage(n);
                Assert.Single(sheet.GetImages());
                Assert.Empty(print.GetPage(n).GetImages());
                Assert.Contains("CONFIDENTIAL", sheet.Text);
                Assert.Contains($"DN-00430{n}", sheet.Text);
                Assert.Equal(sheet.Text, print.GetPage(n).Text);
                Assert.InRange(Math.Abs(sheet.Width * 25.4 / 72 - 297), 0, 0.1);
                Assert.InRange(Math.Abs(sheet.Height * 25.4 / 72 - 210), 0, 0.1);
            }
        }
    }

    [Fact]
    public async Task Build_CalibrationSheet_PlacesBothAxesAndFourCrossesAtMeasuredOffsets()
    {
        var report = await Sample44_PrintCalibration.Build().PaginateAsync();
        var page = Assert.Single(report.Pages);
        var lines = page.Primitives.OfType<DrawLinePrimitive>().ToArray();
        Assert.Equal(210, lines.Length);
        Assert.Equal(105, lines.Count(line => line.From.X == line.To.X && line.From.Y != line.To.Y));
        Assert.Equal(105, lines.Count(line => line.From.Y == line.To.Y && line.From.X != line.To.X));
        foreach (var x in new[] { 50, 150 })
        {
            foreach (var y in new[] { 80, 180 })
            {
                Assert.Contains(lines, line => Near(line.From.X.ToMm(), x - 4) && Near(line.To.X.ToMm(), x + 4)
                    && Near(line.From.Y.ToMm(), y));
                Assert.Contains(lines, line => Near(line.From.Y.ToMm(), y - 4) && Near(line.To.Y.ToMm(), y + 4)
                    && Near(line.From.X.ToMm(), x));
            }
        }

        static bool Near(double actual, int expected) => Math.Abs(actual - expected) <= 0.1;
    }
}
