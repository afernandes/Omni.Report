using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Samples.CodeFirst.Reports.RichText;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample32_RichReceipt
{
    public const string SourceName = "ReceiptOrders";
    private static readonly Color Ink = Color.FromHex("#164E63");

    public static Report Build() => BuildFor(ReceiptOrder.All[0].Id);

    public static Report BuildFor(int id)
    {
        var order = ReceiptOrder.All.Single(o => o.Id == id);
        return ReportBuilder.Create("Payment receipt")
            .Page(p => p.CustomPaper("Receipt", 100, 110).Margins(8))
            .DataSource(SourceName, new[] { order }).DetailDataSet(SourceName)
            .Detail(d => d.Height(90)
                .Label("NORTH   /   STUDIO").At(0, 0).Size(84, 9).Font("Arial", 15, FontStyle.Bold).Color(Ink)
                .Text(t => t.Literal("Receipt #").Expression("Fields.Id", r => r.Bold())
                    .Literal("   /   ").Expression("Fields.Customer", r => r.Italic()))
                .At(0, 11).Size(84, 10).Font("Arial", 11)
                .Text(t => t.Expression("Fields.Item", r => r.Bold())
                    .Literal("   /   ").Expression("Fields.Subtotal", r => r.Format("C2"))
                    .Paragraph(p => p.SpaceBefore(2).Literal("Discount   ")
                        .Expression("Fields.Discount", r => r.Format("C2")
                            .Bind("Style.ForeColor", "IIf(Fields.Discount > 0, '#047857', '#475569')"))))
                .At(0, 30).Size(84, 20).Font("Arial", 11)
                .Text(t => t.Literal("Paid   ").Expression("Fields.Total", r => r.Bold().Color(Ink).Format("C2")))
                .At(0, 55).Size(84, 12).Font("Arial", 16)
                .Label("Thank you for your purchase.").At(0, 76).Size(84, 8).Font("Arial", 10).Color(Ink))
            .Build();
    }

    // Canvas receives resolved values directly, without a data source or expression engine.
    public static RenderedReport Record(ITextMeasurer measurer)
    {
        var order = ReceiptOrder.All[0];
        var culture = CultureInfo.GetCultureInfo("pt-BR");
        using var recorder = new RecordingRenderingContext(measurer);
        var paper = new PaperSize("Receipt", 100.Mm(), 110.Mm());
        recorder.DrawPage(new PhysicalPageSetup(paper), page =>
        {
            page.FormattedText(t => t.At(8, 8).Width(84)
                .Literal("NORTH   /   STUDIO", r => r.Font("Arial", 15).Bold().Color(Ink))
                .Paragraph(p => p.SpaceBefore(5).Literal("Receipt #").Literal(order.Id.ToString(culture), r => r.Bold())
                    .Literal("   /   ").Literal(order.Customer, r => r.Italic()))
                .Paragraph(p => p.SpaceBefore(12).Literal(order.Item, r => r.Bold())
                    .Literal("   /   ").Literal(order.Subtotal.ToString("C2", culture)))
                .Paragraph(p => p.SpaceBefore(2).Literal("Discount   ")
                    .Literal(order.Discount.ToString("C2", culture),
                        r => r.Color(Color.FromHex(order.Discount > 0 ? "#047857" : "#475569"))))
                .Paragraph(p => p.SpaceBefore(10).Literal("Paid   ", r => r.Font("Arial", 16))
                    .Literal(order.Total.ToString("C2", culture), r => r.Font("Arial", 16).Bold().Color(Ink)))
                .Paragraph(p => p.SpaceBefore(12).Literal("Thank you for your purchase.", r => r.Color(Ink))));
        });
        return recorder.ToRenderedReport("Payment receipt");
    }
}
