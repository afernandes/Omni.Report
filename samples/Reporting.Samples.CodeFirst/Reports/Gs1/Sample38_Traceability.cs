using Reporting.Barcode;
using Reporting.Barcode.Gs1;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public sealed class Sample38_Traceability() : Gs1LabelExample("38", "gs1-traceability", "Product traceability", 90, 42)
{
    protected override void Compose(BandContent detail) => detail
        .Label("Roasted coffee   500 g").Bounds(4, 10, 57, 6).Font("Arial", 12, FontStyle.Bold)
        .Text("GTIN  {Fields.Gtin}").Bounds(4, 18, 58, 6).Font("Arial", 9)
        .Text("LOT  {Fields.Lot}   SN  {Fields.Serial}").Bounds(4, 25, 58, 6).Font("Arial", 9)
        .Text("MFG  {Fields.Production}   EXP  {Fields.Expiry}").Bounds(4, 32, 58, 6).Font("Arial", 9)
        .DataMatrix("", BarcodeMatrixShape.Square, 24, 24).Gs1(new Gs1Definition
        {
            Profile = BarcodeApplicationProfile.RetailPointOfSale,
            Fields = new(new Gs1Field[]
            {
                new("01", "Fields.Gtin", true), new("11", "Fields.Production", true),
                new("17", "Fields.Expiry", true), new("10", "Fields.Lot", true), new("21", "Fields.Serial", true)
            })
        }).Bounds(65, 15, 16.51, 16.51);

    protected override void Draw(CanvasPage page, Gs1LabelRow row)
    {
        page.Text("Roasted coffee   500 g", b => b.At(4, 10).Size(57, 6).Font("Arial", 12, FontStyle.Bold));
        page.Text($"GTIN  {row.Gtin}", b => b.At(4, 18).Size(58, 6).Font("Arial", 9));
        page.Text($"LOT  {row.Lot}   SN  {row.Serial}", b => b.At(4, 25).Size(58, 6).Font("Arial", 9));
        page.Text($"MFG  {row.Production}   EXP  {row.Expiry}", b => b.At(4, 32).Size(58, 6).Font("Arial", 9));
        var data = Gs1Validator.Validate([new("01", row.Gtin), new("11", row.Production), new("17", row.Expiry),
            new("10", row.Lot), new("21", row.Serial)], Gs1Target.DataMatrix, Gs1Profile.RetailPointOfSale);
        page.Gs1(data, Box(65, 15, 16.51, 16.51), options: new DataMatrixOptions { Columns = 24, Rows = 24 });
    }
}
