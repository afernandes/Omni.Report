using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>One physical label per record. The same template feeds the Designer and Code First.</summary>
public abstract class Gs1LabelExample(string number, string slug, string title, double width, double height) : ILabelExample
{
    public static IReadOnlyList<Gs1LabelExample> All { get; } =
        [new Sample37_Logistics(), new Sample38_Traceability(), new Sample39_Retail()];

    public string Number => number;
    public string Slug => slug;
    public string Title => title;
    public const string BaseAddress = "https://example.org";
    protected static readonly Color Ink = Color.FromHex("#155E75");

    public Report Build(int count = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return ReportBuilder.Create(title)
            .UseDigitalLink(BaseAddress)
            .Page(p => p.CustomPaper(title, width, height).Margins(0))
            .DataSource("Labels", Enumerable.Range(1, count).Select(Gs1LabelRow.Create))
            .DetailDataSet("Labels")
            .Detail(d =>
            {
                d.Height(height - 0.5)
                    .Label(title).Bounds(4, 2, width - 35, 6).Font("Arial", 11, FontStyle.Bold).Color(Ink)
                    .Text("{Fields.Reference}").Bounds(width - 31, 2, 27, 6).Font("Arial", 9).AlignRight();
                Compose(d);
            }).Build();
    }

    protected abstract void Compose(BandContent detail);
    protected abstract void Draw(CanvasPage page, Gs1LabelRow row);

    public RenderedReport Record(ITextMeasurer metrics, int count = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        using var recorder = new RecordingRenderingContext(metrics);
        var setup = Build(1).Definition.PageSetup;
        for (int i = 1; i <= count; i++)
        {
            var row = Gs1LabelRow.Create(i);
            recorder.DrawPage(setup, page =>
            {
                page.Text(title, b => b.At(4, 2).Size(width - 35, 6).Font("Arial", 11, FontStyle.Bold).Color(Ink));
                page.Text(row.Reference, b => b.At(width - 31, 2).Size(27, 6).Font("Arial", 9).AlignRight());
                Draw(page, row);
            });
        }
        return recorder.ToRenderedReport();
    }

    protected static Rectangle Box(double x, double y, double w, double h) =>
        new(x.Mm(), y.Mm(), w.Mm(), h.Mm());
}
