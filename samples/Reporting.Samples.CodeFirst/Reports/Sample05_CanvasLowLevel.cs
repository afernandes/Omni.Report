using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>A certificate and a tabular invoice drawn with immediate canvas commands.</summary>
public static class Sample05_CanvasLowLevel
{
    private static readonly Color CertificateGold = Color.FromRgb(0x96, 0x6C, 0x29);
    private static readonly TextStyle CaptionStyle = new(new Font("Arial", 9), Color.Gray);

    /// <summary>Records the two pages for the viewer and document exporters.</summary>
    public static RenderedReport Record(ITextMeasurer measurer)
    {
        using var recorder = new RecordingRenderingContext(measurer);
        Render(recorder);
        return recorder.ToRenderedReport("canvas-low-level");
    }

    /// <summary>Draws both pages and measures text on the supplied context.</summary>
    public static void Render(IRenderingContext ctx) => RenderPages(ctx, null);

    /// <summary>Draws both pages with a caller-supplied text measurer.</summary>
    public static void Render(IRenderingContext ctx, ITextMeasurer measurer)
    {
        ArgumentNullException.ThrowIfNull(measurer);
        RenderPages(ctx, measurer);
    }

    private static void RenderPages(IRenderingContext ctx, ITextMeasurer? measurer)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ctx.DrawPage(PageSetup.A4Portrait, page => DrawCertificate(page, measurer));
        ctx.DrawPage(PageSetup.A4Portrait, page => DrawInvoice(page, measurer));
    }

    private static void DrawCertificate(CanvasPage page, ITextMeasurer? measurer)
    {
        var width = page.Setup.PageWidth;
        var margin = 20.Mm();
        var contentWidth = width - margin * 2;

        void Border(Unit inset, PenStyle pen) => page.Rectangle(box => box
            .At(inset, inset)
            .Size(width - inset * 2, page.Setup.PageHeight - inset * 2)
            .Stroke(pen));

        Border(margin, new PenStyle(CertificateGold, 1.5.Pt()));
        Border(margin + 3.Mm(), new PenStyle(CertificateGold, 0.5.Pt()));

        const string title = "CERTIFICADO";
        var titleStyle = new TextStyle(new Font("Times New Roman", 28, FontStyle.Bold),
            Color.Black, HorizontalAlignment.Center);
        var titleSize = measurer?.Measure(title, titleStyle) ?? page.MeasureText(title, titleStyle);
        var titleY = 50.Mm();
        page.Text(title, text => text.At((width - titleSize.Width) / 2, titleY).Size(titleSize).Style(titleStyle));
        page.Text("Conclusão de Curso", text => text
            .At(margin, titleY + titleSize.Height + 2.Mm()).Size(contentWidth, 8.Mm())
            .Font("Times New Roman", 14, FontStyle.Italic).Color(Color.Gray).Center());

        // A direct drawing routine can share the open page with fluent commands.
        DrawOrnament(page.Context, width / 2, 78.Mm(), 80.Mm());

        const string body =
            "Certificamos que ANDERSON FERNANDES concluiu com aproveitamento o curso de " +
            "DESIGN DE RELATÓRIOS BANDADOS, com carga horária total de 40 horas, " +
            "atendendo aos requisitos estabelecidos pelo regulamento da instituição.";
        page.Text(body, text => text.At(margin + 15.Mm(), 95.Mm()).Size(contentWidth - 30.Mm(), 40.Mm())
            .Font("Georgia", 12).Center());
        DrawSignatureLines(page);
    }

    private static void DrawOrnament(IRenderingContext context, Unit centerX, Unit y, Unit span)
    {
        var half = span / 2;
        var pen = new PenStyle(CertificateGold, 0.7.Pt());

        context.DrawPath(path => path.MoveTo(new Point(centerX - half, y))
            .LineTo(new Point(centerX - 3.Mm(), y)), pen, fill: null);
        context.DrawPath(path => path.MoveTo(new Point(centerX + 3.Mm(), y))
            .LineTo(new Point(centerX + half, y)), pen, fill: null);
        context.DrawPath(path => path.MoveTo(new Point(centerX, y - 2.Mm()))
            .LineTo(new Point(centerX + 2.5.Mm(), y))
            .LineTo(new Point(centerX, y + 2.Mm()))
            .LineTo(new Point(centerX - 2.5.Mm(), y))
            .Close(), pen, new BrushStyle(CertificateGold));
    }

    private static void DrawSignatureLines(CanvasPage page)
    {
        var y = 165.Mm();
        var width = 70.Mm();
        var inset = 30.Mm();
        var rightEdge = page.Setup.PageWidth - inset;
        var coordinator = new CanvasColumn(inset, inset + width);
        var director = new CanvasColumn(rightEdge - width, rightEdge);
        var pen = new PenStyle(Color.Black, 0.5.Pt());
        page.Line(line => line.From(coordinator.Left, y).To(coordinator.Right, y), pen);
        page.Line(line => line.From(director.Left, y).To(director.Right, y), pen);

        var nameStyle = new TextStyle(new Font("Arial", 10, FontStyle.Bold), Color.Black, HorizontalAlignment.Center);
        var roleStyle = CaptionStyle with { HorizontalAlignment = HorizontalAlignment.Center };
        void Signature(CanvasColumn column, string name, string role)
        {
            page.Text(name, column.At(y + 2.Mm(), 5.Mm()), nameStyle);
            page.Text(role, column.At(y + 7.Mm(), 5.Mm()), roleStyle);
        }

        Signature(coordinator, "Maria Silva", "Coordenadora do Curso");
        Signature(director, "João Pereira", "Diretor Geral");
    }

    private static void DrawInvoice(CanvasPage page, ITextMeasurer? measurer)
    {
        var margin = 20.Mm();
        var right = page.Setup.PageWidth - margin;
        var width = page.Setup.PageWidth - margin * 2;
        page.Rectangle(box => box.At(margin, margin).Size(width, 15.Mm()).Fill(Color.FromRgb(0xC2, 0x41, 0x0C)));
        page.Text("FATURA Nº 2026/0042", text => text.At(margin + 4.Mm(), margin + 3.Mm())
            .Size(width - 8.Mm(), 9.Mm()).Font("Arial", 16, FontStyle.Bold).Color(Color.White));

        DrawInvoiceTable(page, margin + 25.Mm(), margin, right);

        const string pageNumber = "Página 2 de 2";
        var pageNumberSize = measurer?.Measure(pageNumber, CaptionStyle) ?? page.MeasureText(pageNumber, CaptionStyle);
        var footerY = page.Setup.PageHeight - margin;
        page.Text("Emitido em 25/05/2026", text => text.At(margin, footerY).Size(60, 5).Style(CaptionStyle));
        page.Text(pageNumber, text => text.At(right - pageNumberSize.Width, footerY)
            .Size(pageNumberSize.Width, 5.Mm()).Style(CaptionStyle));
    }

    private static void DrawInvoiceTable(CanvasPage page, Unit top, Unit left, Unit right)
    {
        var rowHeight = 8.Mm();
        var padding = 2.Mm();
        var total = new CanvasColumn(right - 32.Mm(), right - padding);
        var price = new CanvasColumn(total.Left - 28.Mm(), total.Left - padding);
        var quantity = new CanvasColumn(price.Left - 20.Mm(), price.Left - padding);
        var description = new CanvasColumn(left + padding, quantity.Left);
        var header = new TextStyle(new Font("Arial", 10, FontStyle.Bold), Color.White);
        var numericHeader = header with { HorizontalAlignment = HorizontalAlignment.Right };
        var cell = new TextStyle(new Font("Arial", 10), Color.Black);
        var number = cell with { HorizontalAlignment = HorizontalAlignment.Right };
        var separator = new PenStyle(Color.LightGray, 0.3.Pt());

        page.Rectangle(box => box.At(left, top).Size(right - left, rowHeight).Fill(Color.FromRgb(0x33, 0x33, 0x33)));
        var headerY = top + 1.Mm();
        page.Text("Descrição", description.At(headerY, rowHeight), header);
        page.Text("Qtd", quantity.At(headerY, rowHeight), numericHeader);
        page.Text("Unitário", price.At(headerY, rowHeight), numericHeader);
        page.Text("Total", total.At(headerY, rowHeight), numericHeader);

        var rows = new (string Description, int Quantity, decimal UnitPrice, decimal Total)[]
        {
            ("Farinha de Trigo 25kg", 12, 148.90m, 1786.80m),
            ("Açúcar Refinado 1kg", 48, 4.20m, 201.60m),
            ("Fermento Biológico 100g", 6, 11.75m, 70.50m),
            ("Embalagem PE 5kg", 30, 0.95m, 28.50m),
        };

        var rowY = top + rowHeight;
        foreach (var row in rows)
        {
            page.Line(line => line.From(left, rowY + rowHeight).To(right, rowY + rowHeight), separator);
            var textY = rowY + padding;
            page.Text(row.Description, description.At(textY, rowHeight), cell);
            page.Text(row.Quantity.ToString(), quantity.At(textY, rowHeight), number);
            page.Text(row.UnitPrice.ToString("C"), price.At(textY, rowHeight), number);
            page.Text(row.Total.ToString("C"), total.At(textY, rowHeight), number);
            rowY += rowHeight;
        }

        var lineY = rowY + 1.Mm();
        page.Line(line => line.From(price.Left, lineY).To(right, lineY), new PenStyle(Color.Black, 0.7.Pt()));
        var totalStyle = new TextStyle(new Font("Arial", 11, FontStyle.Bold), Color.Black, HorizontalAlignment.Right);
        var totalY = rowY + 3.Mm();
        page.Text("TOTAL", price.At(totalY, rowHeight), totalStyle);
        page.Text(rows.Sum(row => row.Total).ToString("C"), total.At(totalY, rowHeight), totalStyle);
    }
}
