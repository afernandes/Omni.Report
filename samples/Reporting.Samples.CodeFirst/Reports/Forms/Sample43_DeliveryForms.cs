using Reporting.Barcode;
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample43_DeliveryForms
{
    private static readonly PageWatermark Notice = new()
    {
        Text = new WatermarkText("CONFIDENTIAL") { Opacity = 0.14, Font = new Font("Arial", 34, FontStyle.Bold) }
    };

    private static PageForm Artwork() => new(DeliveryFormArtwork.Create())
    {
        Destinations = PageFormDestination.Digital
    };

    private static DeliveryOrder[] Orders() =>
    [
        new("North Pier Stores", "DN-004301", "Harbor Terminal   /   Dock 04", 1250.50m),
        new("West End Market", "DN-004302", "Central Depot   /   Dock 11", 879.25m)
    ];

    public static Report Build() => ReportBuilder.Create("Delivery notes")
        .Page(p => p.A4().Landscape().Margins(12, 14, 13, 15).Form(Artwork()).Watermark(Notice))
        .DataSource("Orders", Orders())
        .DetailDataSet("Orders")
        .Detail(d => d.Height(184)
            .Text("{Fields.Customer}").Bounds(7, 46, 160, 12).Font("Arial", 18, FontStyle.Bold)
            .Text("{Fields.Reference}").Bounds(185, 46, 74, 12).Font("Arial", 16, FontStyle.Bold)
            .Text("{Fields.Route}").Bounds(7, 86, 160, 12).Font("Arial", 14)
            .Text("{Fields.ValueText}").Bounds(185, 86, 74, 12).Font("Arial", 16)
            .Barcode("Fields.Reference", Elements.BarcodeSymbology.Code128).Bounds(7, 122, 85, 20).ShowText(false)
            .Text("{Fields.Reference}").Bounds(7, 143, 85, 7).Font("Arial", 10).Center())
        .Build();

    public static RenderedReport Record(ITextMeasurer metrics)
    {
        using var recorder = new RecordingRenderingContext(metrics);
        var setup = PhysicalPageSetup.A4Portrait with
        {
            Orientation = Orientation.Landscape,
            Margins = new Thickness(15.Mm(), 12.Mm(), 14.Mm(), 13.Mm()),
            Form = Artwork(),
            Watermark = Notice
        };
        foreach (var order in Orders())
        {
            recorder.DrawPage(setup, page =>
            {
                page.Text(order.Customer, b => b.At(22, 58).Size(160, 12).Font("Arial", 18, FontStyle.Bold));
                page.Text(order.Reference, b => b.At(200, 58).Size(74, 12).Font("Arial", 16, FontStyle.Bold));
                page.Text(order.Route, b => b.At(22, 98).Size(160, 12).Font("Arial", 14));
                page.Text(order.ValueText, b => b.At(200, 98).Size(74, 12).Font("Arial", 16));
                var code = Barcode1DEncoder.Encode(BarcodeSymbology.Code128, order.Reference);
                page.Barcode(code.NormalizedBars(), b => b.At(22, 134).Size(85, 20));
                page.Text(order.Reference, b => b.At(22, 155).Size(85, 7).Font("Arial", 10).Center());
            });
        }
        return recorder.ToRenderedReport();
    }
}
