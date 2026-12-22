using Reporting.Barcode;
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Four labels with two independently rotated frames and machine-readable vector symbols.</summary>
public static class Sample36D_GroupedLabels
{
    private const double Margin = 12.7;
    private const double Pitch = 95.25;
    private const double Side = 88.9;
    private static readonly Color Ink = Color.FromHex("#124559");
    private static readonly Color Accent = Color.FromHex("#098579");

    public static Report Build() => Build(0);

    public static Report Build(int firstId)
    {
        var logo = Convert.FromBase64String(Sample26_WatermarkedInvoice.Logo);
        return ReportBuilder.Create("Grouped labels")
            .Page(p => p.A4().Margins(Margin))
            .Detail(d =>
            {
                d.Height(Pitch * 2);
                for (int i = 0; i < 4; i++)
                {
                    int id = checked(firstId + i);
                    var outer = Frame(i);
                    d.Rectangle(group => group.Rectangle(label => label
                        .Rectangle().Bounds(0, 0, 83.82, 1.27).Fill(Accent)
                        .Image(bytes: logo).Bounds(5, 7, 12, 12)
                        .Label("NORTH DEPOT").Bounds(21, 7, 58, 7).Font("Arial", 13, FontStyle.Bold).Color(Ink)
                        .Label($"DISPATCH    /    {i * 90}°").Bounds(21, 15, 58, 6).Font("Arial", 9).Color(Accent)
                        .Barcode($"'OMNI{id}'").Bounds(4, 25, 76, 20).Font("Arial", 9)
                        .Label($"Shelf-{id}").Bounds(6, 54, 40, 9).Font("Arial", 15, FontStyle.Bold).Color(Ink)
                        .Label("Scan to locate").Bounds(6, 65, 40, 7).Font("Arial", 10)
                        .Barcode($"'Shelf-{id}'", Elements.BarcodeSymbology.QrCode).Bounds(48, 48, 33, 33))
                        .Bounds(2.54, 2.54, 83.82, 83.82).Angle(90))
                        .Bounds(outer.X.ToMm(), outer.Y.ToMm(), Side, Side).Angle(OuterAngle(i));
                }
            }).Build();
    }

    public static RenderedReport Record(ITextMeasurer measurer)
    {
        using var recorder = new RecordingRenderingContext(measurer);
        Draw(recorder);
        return recorder.ToRenderedReport();
    }

    public static void Draw(IRenderingContext context) => Draw(context, 0);

    public static void Draw(IRenderingContext context, int firstId)
    {
        var logo = Convert.FromBase64String(Sample26_WatermarkedInvoice.Logo);
        context.DrawPage(PhysicalPageSetup.A4Portrait, page =>
        {
            for (int i = 0; i < 4; i++)
            {
                int id = checked(firstId + i);
                var outer = Frame(i);
                var physical = outer with { X = outer.X + Margin.Mm(), Y = outer.Y + Margin.Mm() };
                page.Container(physical, OuterAngle(i), group =>
                    group.Container(new Rectangle(2.54.Mm(), 2.54.Mm(), 83.82.Mm(), 83.82.Mm()), 90, label =>
                    {
                        var linear = Barcode1DEncoder.Encode(BarcodeSymbology.Code128, $"OMNI{id}",
                            barHeight: 50, quietZoneModules: 10);
                        var qr = QrEncoder.ToGeometry(QrEncoder.EncodeUtf8($"Shelf-{id}"), quietZoneModules: 4);
                        label.Rectangle(b => b.At(0, 0).Size(83.82, 1.27).Fill(Accent));
                        label.Image(logo, b => b.At(5, 7).Size(12, 12));
                        label.Text("NORTH DEPOT", b => b.At(21, 7).Size(58, 7).Font("Arial", 13, FontStyle.Bold).Color(Ink));
                        label.Text($"DISPATCH    /    {i * 90}°", b => b.At(21, 15).Size(58, 6).Font("Arial", 9).Color(Accent));
                        label.Barcode(linear.NormalizedBars(), b => b.At(4, 25).Size(76, 20)
                            .Style(TextStyle.Default.WithFont(new Font("Arial", 9))).Caption($"OMNI{id}"));
                        label.Text($"Shelf-{id}", b => b.At(6, 54).Size(40, 9).Font("Arial", 15, FontStyle.Bold).Color(Ink));
                        label.Text("Scan to locate", b => b.At(6, 65).Size(40, 7).Font("Arial", 10));
                        label.QrCode(qr.NormalizedBars(), b => b.At(48, 48).Size(33, 33));
                    }));
            }
        });
    }

    private static Rectangle Frame(int index) =>
        new((index % 2 * Pitch).Mm(), (index / 2 * Pitch).Mm(), Side.Mm(), Side.Mm());

    private static int OuterAngle(int index) => (index * 90 + 270) % 360;
}
