using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class CanvasSampleTests
{
    [Fact]
    public void Render_CertificateAndInvoice_PreservesPageGeometryAndInvoiceTotal()
    {
        var metrics = new AverageWidthTextMeasurer();
        using var recorder = new RecordingRenderingContext(metrics);
        Sample05_CanvasLowLevel.Render(recorder);
        var pages = recorder.ToRenderedReport().Pages;
        Assert.Equal(2, pages.Count);
        Assert.All(pages, page => Assert.Equal(PageSetup.A4Portrait, page.PageSetup));

        var certificate = pages[0].Primitives.OfType<DrawTextPrimitive>().ToArray();
        var title = certificate[0];
        var measured = metrics.Measure(title.Text, title.Style);
        Assert.Equal("CERTIFICADO", title.Text);
        Assert.Equal(measured, title.Bounds.Size);
        Assert.Equal((PageSetup.A4Portrait.PageWidth - measured.Width) / 2, title.Bounds.X);
        Assert.Equal(50.Mm(), title.Bounds.Y);
        Assert.Equal("Diretor Geral", certificate[^1].Text);

        var invoice = pages[1].Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal("FATURA Nº 2026/0042", invoice[0].Text);
        var totalColumnRight = PageSetup.A4Portrait.PageWidth - 20.Mm() - 2.Mm();
        Assert.Equal(totalColumnRight, invoice.Single(text => text.Text == "Total").Bounds.Right);
        Assert.Equal(totalColumnRight, invoice.Single(text => text.Text == 1786.80m.ToString("C")).Bounds.Right);
        Assert.Equal("TOTAL", invoice[^4].Text);
        Assert.Equal(2087.40m.ToString("C"), invoice[^3].Text);
        Assert.Equal(totalColumnRight, invoice[^3].Bounds.Right);
        Assert.Equal("Página 2 de 2", invoice[^1].Text);
    }

    [Fact]
    public void Record_ReusedColumns_AlignsSignaturesAndAllInvoiceRows()
    {
        var pages = Sample05_CanvasLowLevel.Record(new AverageWidthTextMeasurer()).Pages;
        var signatureLines = pages[0].Primitives.OfType<DrawLinePrimitive>().ToArray();
        var signatures = pages[0].Primitives.OfType<DrawTextPrimitive>().TakeLast(4).Chunk(2).ToArray();
        Assert.Equal(2, signatureLines.Length);
        for (int i = 0; i < signatureLines.Length; i++)
        {
            var line = signatureLines[i];
            Assert.All(signatures[i], text =>
            {
                Assert.Equal(line.From.X, text.Bounds.X);
                Assert.Equal(line.To.X, text.Bounds.Right);
                Assert.Equal(HorizontalAlignment.Center, text.Style.HorizontalAlignment);
            });
            Assert.Equal(line.From.Y + 2.Mm(), signatures[i][0].Bounds.Y);
            Assert.Equal(line.From.Y + 7.Mm(), signatures[i][1].Bounds.Y);
        }

        var texts = pages[1].Primitives.OfType<DrawTextPrimitive>().ToArray();
        var headers = texts.Skip(1).Take(4).ToArray();
        var rows = texts.Skip(5).Take(16).Chunk(4);
        var rowY = 20.Mm() + 25.Mm() + 8.Mm() + 2.Mm();
        foreach (var row in rows)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                Assert.Equal(headers[i].Bounds with { Y = rowY }, row[i].Bounds);
                var alignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                Assert.Equal(alignment, row[i].Style.HorizontalAlignment);
            }
            rowY += 8.Mm();
        }
    }

    [Fact]
    public void Render_ExplicitMeasurer_UsesItsMetricsForTitleAndPageNumber()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        var metrics = new AverageWidthTextMeasurer { AverageWidthRatio = 0.8, LineHeightRatio = 1.5 };
        Sample05_CanvasLowLevel.Render(recorder, metrics);

        var pages = recorder.ToRenderedReport().Pages;
        var title = pages[0].Primitives.OfType<DrawTextPrimitive>().First();
        var pageNumber = pages[1].Primitives.OfType<DrawTextPrimitive>().Last();
        Assert.Equal(metrics.Measure(title.Text, title.Style), title.Bounds.Size);
        Assert.Equal(metrics.Measure(pageNumber.Text, pageNumber.Style).Width, pageNumber.Bounds.Width);
        Assert.Equal(PageSetup.A4Portrait.PageWidth - 20.Mm(), pageNumber.Bounds.Right);
    }
}
