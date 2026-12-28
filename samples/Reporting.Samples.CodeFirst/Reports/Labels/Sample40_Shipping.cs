using Reporting.Barcode;
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public sealed class Sample40_Shipping(int angle = 0, bool fixedGrid = false) : ILabelExample
{
    public string Number => "40";
    public string Slug => "pdf417-shipping";
    public string Title => "Shipping  /  PDF417";
    private static readonly Color Ink = Color.FromHex("#155E75");
    private readonly Rectangle _box = angle switch
    {
        0 or 180 => new(10.Mm(), 34.Mm(), 80.Mm(), 32.Mm()),
        90 or 270 => new(34.Mm(), 10.Mm(), 32.Mm(), 80.Mm()),
        _ => throw new ArgumentOutOfRangeException(nameof(angle))
    };

    public Report Build(int count = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return ReportBuilder.Create(Title)
            .Page(p => p.CustomPaper(Title, 100, 100).Margins(0))
            .DataSource("Parcels", Enumerable.Range(1, count).Select(i => new ShippingLabel(i)))
            .DetailDataSet("Parcels")
            .Detail(d => d.Height(99.5)
                .Label(Title).Bounds(4, 2, 60, 6).Font("Arial", 11, FontStyle.Bold).Color(Ink)
                .Text("{Fields.Reference}").Bounds(65, 2, 31, 6).Font("Arial", 10).AlignRight()
                .Pdf417("Fields.Tracking", options =>
                {
                    if (fixedGrid) options.Columns(4).Rows(12);
                }).Bounds(_box.X.ToMm(), _box.Y.ToMm(), _box.Width.ToMm(), _box.Height.ToMm()).Angle(angle)
                .Text("{Fields.Route}").Bounds(4, 91, 61, 6).Font("Arial", 10, FontStyle.Bold)
                .Text("{Fields.Tracking}").Bounds(65, 91, 31, 6).Font("Arial", 8).AlignRight())
            .Build();
    }

    public RenderedReport Record(ITextMeasurer metrics, int count = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        using var recorder = new RecordingRenderingContext(metrics);
        var setup = Build(1).Definition.PageSetup;
        var options = fixedGrid ? new Pdf417Options { Columns = 4, Rows = 12 } : null;
        for (int i = 1; i <= count; i++)
        {
            var row = new ShippingLabel(i);
            recorder.DrawPage(setup, page =>
            {
                page.Text(Title, b => b.At(4, 2).Size(60, 6).Font("Arial", 11, FontStyle.Bold).Color(Ink));
                page.Text(row.Reference, b => b.At(65, 2).Size(31, 6).Font("Arial", 10).AlignRight());
                page.Pdf417(row.Tracking, _box, angle, options: options);
                page.Text(row.Route, b => b.At(4, 91).Size(61, 6).Font("Arial", 10, FontStyle.Bold));
                page.Text(row.Tracking, b => b.At(65, 91).Size(31, 6).Font("Arial", 8).AlignRight());
            });
        }
        return recorder.ToRenderedReport();
    }
}
