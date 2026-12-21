using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample26_WatermarkedInvoice
{
    private const string Title = "Invoice 1042";
    private const string Balance = "Amount due: $360.00";
    private static readonly TextStyle Heading = TextStyle.Default.WithFont(new Font("Arial", 20, FontStyle.Bold));
    // Convert the margin and local coordinates separately, just like the band layout.
    private static readonly Unit Margin = 15.Mm();
    private static readonly Rectangle TitleBounds = new(Margin + 5.Mm(), Margin + 10.Mm(), 160.Mm(), 12.Mm());
    private static readonly Rectangle BalanceBounds = new(Margin + 5.Mm(), Margin + 33.Mm(), 160.Mm(), 10.Mm());
    private static readonly Rectangle NumberBounds = new(Margin + 155.Mm(), Margin + 225.Mm(), 10.Mm(), 8.Mm());

    // A transparent 32 x 32 PNG. A host can supply File.ReadAllBytes("logo.png") here.
    internal const string Logo = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAU0lEQVR4nO3RsQ0AIAwDwQzBiozB7KYhLUgIsEhcuP5TYqU2Y44aF0AAAW4AMEYBeFyAHACwALOIAPEAYALABOxGBBAgDuDpVhc4tb8A9BdYKkAHStpwpLynjgYAAAAASUVORK5CYII=";

    public static PageWatermark Watermark { get; } = new()
    {
        Area = WatermarkArea.Content,
        Image = new WatermarkImage(Convert.FromBase64String(Logo))
        {
            Mode = WatermarkImageMode.Center,
            Scale = 5,
            Opacity = 0.35
        },
        Text = new WatermarkText("DRAFT") { Layer = WatermarkLayer.Foreground, Opacity = 0.45 }
    };

    public const string SourceName = "InvoiceCopies";
    private const int CopyCount = 5;
    private static readonly WatermarkPages DraftPages = new("1,3-5");
    private static readonly PageWatermark Letterhead = Watermark with { Text = null };
    private static readonly PageWatermark Draft = Watermark with { Image = null };
    private static readonly PageWatermark Notice = Draft with { Text = Draft.Text! with { Value = "END OF INVOICE" } };

    public static Report BuildCopies(bool isDraft = true) => ReportBuilder.Create(Title)
        .Page(page => page.A4().Margins(15))
        .Parameters(parameters => parameters.Add("IsDraft", defaultValue: isDraft))
        .DataSource(SourceName, Enumerable.Range(1, CopyCount).Select(number => new { Number = number }).ToArray())
        .DetailDataSet(SourceName)
        .Detail(band => band.Height(245)
            .Label(Title).At(5, 10).Size(160, 12).Font("Arial", 20, FontStyle.Bold)
            .Label(Balance).At(5, 33).Size(160, 10).Font("Arial", 10)
            .Text("Fields.Number").At(155, 225).Size(10, 8).Font("Arial", 10))
        .Watermarks(marks => marks
            .Add("Letterhead", Letterhead)
            .Add("Notice", Notice)
            .Add("Draft", Draft)
            .Apply("Letterhead", WatermarkPages.First)
            .Apply("Notice", WatermarkPages.Last)
            .Apply("Draft", DraftPages, "Parameters.IsDraft"))
        .Build();

    public static RenderedReport RecordCopies(ITextMeasurer measurer, bool isDraft = true)
    {
        using var canvas = new RecordingRenderingContext(measurer);
        for (int number = 1; number <= CopyCount; number++)
        {
            canvas.DrawPage(Setup with { Watermark = null }, page =>
            {
                page.Context.DrawText(Title, TitleBounds, Heading);
                page.Context.DrawText(Balance, BalanceBounds, TextStyle.Default);
                page.Context.DrawText(number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    NumberBounds, TextStyle.Default);
            });
        }
        return canvas.ToRenderedReport(Title, (number, count) =>
        {
            if (WatermarkPages.First.Matches(number, count)) return Letterhead;
            if (WatermarkPages.Last.Matches(number, count)) return Notice;
            return isDraft && DraftPages.Matches(number, count) ? Draft : null;
        });
    }

    public static Report Build() => ReportBuilder.Create(Title)
        .Page(page => page.A4().Margins(15).Watermark(Watermark))
        .Detail(band => band.Height(50)
            .Label(Title).At(5, 10).Size(160, 12).Font("Arial", 20, FontStyle.Bold)
            .Label(Balance).At(5, 33).Size(160, 10).Font("Arial", 10))
        .Build();

    public static void Draw(IRenderingContext canvas)
    {
        canvas.BeginPage(Setup);
        try
        {
            canvas.DrawText(Title, TitleBounds, Heading);
            canvas.DrawText(Balance, BalanceBounds, TextStyle.Default);
        }
        finally { canvas.EndPage(); }
    }

    public static void DrawFluent(IRenderingContext canvas) => canvas.DrawPage(Setup, page =>
    {
        page.Text(Title, text => text.At(TitleBounds.Location).Size(TitleBounds.Size).Style(Heading));
        page.Context.DrawText(Balance, BalanceBounds, TextStyle.Default);
    });

    private static PageSetup Setup => PageSetup.A4Portrait with
    {
        Margins = Thickness.Uniform(Margin),
        Watermark = Watermark
    };
}
