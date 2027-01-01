using Reporting.CodeFirst;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample44_PrintCalibration
{
    public static Report Build() => ReportBuilder.Create("Print calibration")
        .Page(p => p.A4().Margins(10))
        .Detail(d =>
        {
            d.Height(275);
            d.Label("Print calibration   /   A4").Bounds(10, 10, 170, 10).Font("Arial", 17, FontStyle.Bold);
            d.Label("Print at 100% (actual size). Disable fit to page.").Bounds(10, 24, 170, 8);
            d.Label("Measure 100 mm between adjacent cross centers on each axis.").Bounds(10, 33, 170, 8);
            for (int mm = 0; mm <= 100; mm++)
            {
                int length = mm % 10 == 0 ? 5 : mm % 5 == 0 ? 3 : 1;
                d.Line().From(40 + mm, 64 - length).To(40 + mm, 64)
                    .Direction(Elements.LineDirection.Vertical).Thickness(.55);
                d.Line().From(34 - length, 70 + mm).To(34, 70 + mm).Thickness(.55);
                if (mm % 10 != 0) continue;
                var label = mm.ToString(System.Globalization.CultureInfo.InvariantCulture);
                d.Label(label).Bounds(35 + mm, 51, 10, 6).Font("Arial", 8).Center();
                d.Label(label).Bounds(16, 67 + mm, 10, 6).Font("Arial", 8).AlignRight();
            }
            foreach (int x in new[] { 40, 140 })
            {
                foreach (int y in new[] { 70, 170 })
                {
                    d.Line().From(x - 4, y).To(x + 4, y).Thickness(1);
                    d.Line().From(x, y - 4).To(x, y + 4).Direction(Elements.LineDirection.Vertical).Thickness(1);
                }
            }
            d.Label("Top left cross: 50 mm from left edge, 80 mm from top edge.").Bounds(10, 194, 170, 8);
            d.Label("Horizontal: ______ mm     Vertical: ______ mm").Bounds(10, 212, 170, 8);
            d.Label("Printer: __________________________     Tray: __________").Bounds(10, 230, 170, 8);
        })
        .Build();
}
