using Reporting.Barcode.Gs1;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public sealed class Sample37_Logistics() : Gs1LabelExample("37", "gs1-logistics", "Logistics  /  SSCC", 140, 70)
{
    protected override void Compose(BandContent detail) => detail
        .Label("NORTH DEPOT    /    DOCK 04").Bounds(4, 11, 130, 8).Font("Arial", 15, FontStyle.Bold)
        .Barcode("").Gs1(new Gs1Definition
        {
            Profile = BarcodeApplicationProfile.GeneralDistribution,
            Fields = new(new Gs1Field[] { new("00", "Fields.Sscc", true) })
        }).Bounds(14, 22, 111.76, 41).ShowText();

    protected override void Draw(CanvasPage page, Gs1LabelRow row)
    {
        page.Text("NORTH DEPOT    /    DOCK 04", b => b.At(4, 11).Size(130, 8).Font("Arial", 15, FontStyle.Bold));
        var data = Gs1Validator.Validate([new("00", row.Sscc)], Gs1Target.Code128, Gs1Profile.GeneralDistribution);
        page.Gs1(data, Box(14, 22, 111.76, 41));
    }
}
