using Reporting.CodeFirst;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Fixed labels with a vertical heading, a link and a per-record orientation.</summary>
public static class Sample36_RotatedLabels
{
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
