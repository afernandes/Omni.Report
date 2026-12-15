using Reporting.Barcode;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Rendering.Gdi.Tests;

internal static class FidelityReports
{
    private static Rectangle Box(double x, double y, double width, double height) =>
        new(Unit.FromMm(x), Unit.FromMm(y), Unit.FromMm(width), Unit.FromMm(height));

    public static RenderedReport Label()
    {
        using var canvas = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        canvas.BeginPage(new PhysicalPageSetup(new PaperSize("Label", 100.Mm(), 75.Mm()))
        {
            Watermark = new PageWatermark
            {
                Text = new WatermarkText("COPY")
                {
                    Font = new Font("Arial", 15),
                    Color = Color.Blue,
                    Opacity = 0.5,
                    Rotation = WatermarkRotation.Custom,
                    Angle = -20
                }
            }
        });
        canvas.DrawRectangle(Box(2, 2, 96, 71), new PenStyle(Color.Black, Unit.FromMm(0.4)), null);
        canvas.DrawText("AV fi 0123", Box(5, 5, 90, 10),
            new TextStyle(new Font("Arial", 14), Color.Black, HorizontalAlignment.Center, VerticalAlignment.Middle));
        canvas.DrawRectangle(Box(5, 18, 40, 7), null,
            new BrushStyle(Color.Black, Color.White, BackgroundGradientType.Angled, 0));
        canvas.PushClip(Box(55, 18, 18, 7), Unit.Zero);
        canvas.DrawRectangle(Box(50, 16, 28, 12), null, new BrushStyle(Color.Blue));
        canvas.PopClip();
        byte[] logo = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");
        canvas.DrawImage(logo, Box(83, 18, 7, 7));
        var barcode = Barcode1DEncoder.Encode(Reporting.Barcode.BarcodeSymbology.Code128, "ABC123");
        foreach (var bar in barcode.Bars)
        {
            canvas.DrawRectangle(Box(5 + 0.5 * bar.X, 54, 0.5 * bar.Width, 12), null, BrushStyle.Black);
        }
        var qr = QrEncoder.ToGeometry(QrEncoder.EncodeUtf8("ABC123"));
        foreach (var bar in qr.Bars)
        {
            canvas.DrawRectangle(Box(70 + 0.7 * bar.X, 48 + 0.7 * bar.Y, 0.7 * bar.Width, 0.7 * bar.Height),
                null, BrushStyle.Black);
        }
        canvas.EndPage();
        return canvas.ToRenderedReport("Label");
    }

    public static RenderedReport Receipt(bool empty)
    {
        using var canvas = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        canvas.BeginPage(new PhysicalPageSetup(PaperSize.Thermal80,
            Margins: new Thickness(Unit.Zero, 5.Mm(), Unit.Zero, 2.Mm())));
        if (!empty)
        {
            canvas.DrawRectangle(Box(3, 5, 74, 23), null, BrushStyle.Black);
        }
        canvas.EndPage();
        return canvas.ToRenderedReport(empty ? "Empty" : "Receipt");
    }

    public static Task<RenderedReport> Dashboard() =>
        ReportBuilder.Create("Dashboard")
            .Page(p => p.CustomPaper("Sheet", 100, 100).Margins(5))
            .DataSource("Sales", new[] { new { Code = "East", Total = 12m }, new { Code = "West", Total = 24m } })
            .DetailDataSet("Sales")
            .ReportHeader(h => h.Height(52)
                .Chart(ChartKind.Bar, "Sales").At(0, 0).Size(90, 45)
                .Series("Total", "Fields.Code", "Fields.Total"))
            .Detail(d => d.Height(0))
            .ReportFooter(f => f.Height(8)
                .Tablix(t => t.DataSet("Sales").TemplateRows(1, 1,
                    new TablixCell(0, 0, new LabelElement { Text = "Location" }),
                    new TablixCell(0, 1, new LabelElement { Text = "Amount" }),
                    new TablixCell(1, 0, new TextBoxElement { Expression = "Fields.Code" }),
                    new TablixCell(1, 1, new TextBoxElement { Expression = "Fields.Total" })))
                .At(0, 0).Size(90, 8))
            .Build().PaginateAsync();
}
