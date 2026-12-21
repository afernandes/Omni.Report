using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Fixed labels with a vertical heading, a link and a per-record orientation.</summary>
public static class Sample36_RotatedLabels
{
    public static Report BuildSymbols()
    {
        var logo = Convert.FromBase64String(Sample26_WatermarkedInvoice.Logo);
        return ReportBuilder.Create("Rotated symbols")
            .Page(p => p.A4().Margins(15))
            .Detail(d =>
            {
                d.Height(206);
                for (int index = 0; index < 4; index++)
                {
                    int angle = index * 90;
                    int x = index % 2 * 90;
                    int y = index / 2 * 103;
                    bool vertical = angle is 90 or 270;
                    d.Label($"Warehouse   /   {angle}°").Bounds(x, y, 82, 8).Font("Arial", 12, FontStyle.Bold)
                        .Image(bytes: logo).Bounds(x + 4 + (vertical ? 34 : 0), y + (vertical ? 11 : 45), 24, 19).Angle(angle)
                        .Barcode($"'OMNI{index}'").Bounds(x, y + 10, vertical ? 22 : 78, vertical ? 78 : 22)
                        .Font("Arial", 7).Angle(angle)
                        .Barcode($"'Shelf-{index}'", BarcodeSymbology.QrCode)
                        .Bounds(x + 37, y + 40, 42, 38).Angle(angle);
                }
            })
            .Build();
    }

    public static Report BuildRichText()
    {
        var ink = Color.FromHex("#155E75");
        return ReportBuilder.Create("Rotated rich text")
            .Page(p => p.A4().Margins(15))
            .Detail(d =>
            {
                d.Height(85);
                foreach (int angle in new[] { 0, 90, 180, 270 })
                {
                    d.Text(t => t
                        .Paragraph(p => p.Literal("Inventory", r => r.Bold().Color(ink))
                            .Literal($" {angle}°"))
                        .Paragraph(p => p.Literal("Open ")
                            .Literal("Catalog", r => r.Underline().Color(ink)
                                .BackgroundColor(Color.FromHex("#CFFAFE"))
                                .Action(ElementAction.ToUrl("https://example.org/catalog")))))
                        .Bounds(angle / 90 * 45, 2, 42, 76).Angle(angle).Center().AlignMiddle()
                        .BackgroundColor(Color.FromHex("#F1F5F9"));
                }
            })
            .Build();
    }

    public static Report Build(int count = 24, bool rotate = true)
    {
        var products = Enumerable.Range(0, count).Select(i => new
        {
            Code = $"SKU-{i + 1:D6}",
            Degrees = rotate ? i % 4 * 90 : 0
        });
        return ReportBuilder.Create("Rotated labels")
            .Page(p => p.A4().Margins(12.5).Columns(2, spacingMm: 5).Labels(heightMm: 42, rowSpacingMm: 3))
            .DataSource("Products", products).DetailDataSet("Products")
            .Detail(d => d.Height(42)
                .Label("Inventory").Bounds(1, 1, 10, 40).Angle(rotate ? 90 : 0).Center().AlignMiddle()
                .Text("Fields.Code").Bounds(14, 1, 55, 40).Bind("Angle", "Fields.Degrees").Center().AlignMiddle()
                .Label("Catalog").Bounds(72, 1, 14, 40).Angle(rotate ? 270 : 0).Center().AlignMiddle()
                .Color(Color.Blue).Hyperlink("https://example.org/catalog"))
            .Build();
    }
}
