using Reporting.Barcode;
using Reporting.Barcode.Gs1;
using Reporting.CodeFirst;
using Reporting.Rendering.Fluent;

namespace Reporting.Samples.CodeFirst.Reports;

public sealed class Sample39_Retail() : Gs1LabelExample("39", "gs1-retail", "Coffee  /  500 g", 90, 42)
{
    private static readonly Gs1DigitalLink Resolver = new(BaseAddress);

    protected override void Compose(BandContent detail) => detail
        .Barcode("Fields.Ean", Elements.BarcodeSymbology.Ean13).Bounds(4, 9, 43.125, 27).ShowText(false)
        .Text("{Fields.Ean}").Bounds(4, 36, 43.125, 5).Font("Arial", 9).Center()
        .DigitalLink(fields => fields.Bind("01", "Fields.Gtin").Bind("10", "Fields.Lot").Bind("21", "Fields.Serial"),
            profile: Elements.BarcodeApplicationProfile.RetailPointOfSale).Bounds(57, 10, 22.86, 22.86)
        .Label("Scan for details").Bounds(51, 34, 35, 6).Font("Arial", 9).Center();

    protected override void Draw(CanvasPage page, Gs1LabelRow row)
    {
        var ean = Barcode1DEncoder.Encode(BarcodeSymbology.Ean13, row.Ean);
        page.Barcode(ean.NormalizedBars(), b => b.At(4, 9).Size(43.125, 27));
        page.Text(row.Ean, b => b.At(4, 36).Size(43.125, 5).Font("Arial", 9).Center());
        var data = Gs1Validator.Validate([new("01", row.Gtin), new("10", row.Lot), new("21", row.Serial)],
            Gs1Target.DigitalLinkQr, Gs1Profile.RetailPointOfSale);
        page.Gs1(data, Box(57, 10, 22.86, 22.86), digitalLink: Resolver);
        page.Text("Scan for details", b => b.At(51, 34).Size(35, 6).Font("Arial", 9).Center());
    }
}
