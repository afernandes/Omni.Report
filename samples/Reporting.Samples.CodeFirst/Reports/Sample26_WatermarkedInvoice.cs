using Reporting.CodeFirst;
using Reporting.Geometry;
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
    private static readonly Rectangle TitleBounds = new(20.Mm(), 25.Mm(), 160.Mm(), 12.Mm());
    private static readonly Rectangle BalanceBounds = new(20.Mm(), 48.Mm(), 160.Mm(), 10.Mm());

    // A transparent 32 x 32 PNG. A host can supply File.ReadAllBytes("logo.png") here.
    private const string Logo = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAU0lEQVR4nO3RsQ0AIAwDwQzBiozB7KYhLUgIsEhcuP5TYqU2Y44aF0AAAW4AMEYBeFyAHACwALOIAPEAYALABOxGBBAgDuDpVhc4tb8A9BdYKkAHStpwpLynjgYAAAAASUVORK5CYII=";

    public static PageWatermark Watermark { get; } = new()
    {
        Area = WatermarkArea.Content,
        Image = new WatermarkImage(Convert.FromBase64String(Logo))
        {
            Mode = WatermarkImageMode.Center, Scale = 5, Opacity = 0.35
        },
        Text = new WatermarkText("DRAFT") { Layer = WatermarkLayer.Foreground, Opacity = 0.45 }
    };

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
        Margins = Thickness.Uniform(15.Mm()), Watermark = Watermark
    };
}
