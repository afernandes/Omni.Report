using Reporting.CodeFirst;
using Reporting.Samples.CodeFirst.Reports.OrderScripts;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Order fulfillment and reconciled discounts with report-owned Lua and C# modules.</summary>
public static class Sample28_OrderScripts
{
    public const string SourceName = "OrderScriptLines";
    private const string Gross = "Code.LineGross(Fields.Ordered, Fields.UnitPrice)";
    private const string Share = "Code.DiscountShare(Fields.GrossBefore, " + Gross + ", Fields.OrderGross, Fields.OrderDiscount)";
    private const string Net = "Code.LineNet(" + Gross + ", " + Share + ")";
    public const string StatusExpression = "Code.ShippingStatus(Fields.Ordered, Fields.Available)";
    public const string PayableExpression = "Code.PayableLabel(Format(" + Net + ", 'C'))";
    private const string UnitPriceLabel = "Code.PriceLabel(IIF(Fields.UnitPrice = Round(Fields.UnitPrice, 2), " +
        "{Fields.UnitPrice:C}, {Fields.UnitPrice:C3}))";
    private static readonly Color Ink = Color.FromHex("#173A58");

    public static Report Build()
    {
        // The last two orders exercise half-cent rounding and a zero allocation basis.
        OrderScriptLine[] rows =
        [
            new("SO-1001", "Blue pen",     4, 4, 2.50m,  0m, 30m, 0.05m),
            new("SO-1001", "Notebook",     2, 1, 5.00m, 10m, 30m, 0.05m),
            new("SO-1001", "Pencil case",  1, 0, 10.0m, 20m, 30m, 0.05m),
            new("SO-1002", "Sample A",     1, 1, 1.005m, 0m, 2.02m, 0m),
            new("SO-1002", "Sample B",     1, 1, 1.015m, 1m, 2.02m, 0m),
            new("SO-1003", "Gift sticker", 1, 1, 0m,     0m,    0m, 0m)
        ];
        return ReportBuilder.Create("Order scripts")
            .Language("pt-BR")
            .Script("lua", ReadModule("Presentation.lua"), name: "Presentation")
            .Script("CSharp", ReadModule("Finance.csx"), name: "Finance")
            .Page(page => page.A4().Portrait().Margins(14))
            .DataSource(SourceName, rows)
            .DetailDataSet(SourceName)
            .ReportHeader(header => header.Height(18)
                .Label("Order fulfillment").Id("Title").Bounds(0, 0, 182, 10).Font("Arial", 18, FontStyle.Bold).Color(Ink)
                .Label("Availability, allocated discount and amount payable by order").Id("Subtitle").Bounds(0, 11, 182, 6))
            .PageHeader(header => header.Height(9)
                .Label("Item").Id("ItemHeader").Bounds(0, 0, 47, 7).Bold()
                .Label("Order / stock").Id("StockHeader").Bounds(47, 0, 26, 7).Bold()
                .Label("Status").Id("StatusHeader").Bounds(76, 0, 24, 7).Bold()
                .Label("Gross").Id("GrossHeader").Bounds(100, 0, 22, 7).Bold().AlignRight()
                .Label("Discount").Id("DiscountHeader").Bounds(123, 0, 24, 7).Bold().AlignRight()
                .Label("Customer total").Id("NetHeader").Bounds(148, 0, 34, 7).Bold().AlignRight())
            .Group("Order", "Fields.OrderNumber", group => group
                .Header(header => header.Height(9)
                    .Text("Order {Fields.OrderNumber}").Id("OrderNumber").Bounds(0, 1, 182, 7).Bold().Color(Ink))
                .Detail(detail => detail.Height(13)
                    .Text("{Fields.Item}").Id("Item").Bounds(0, 0, 46, 6).Bold()
                    .Text(UnitPriceLabel).Id("UnitPrice").Bounds(0, 6, 46, 6).Font("Arial", 9)
                    .Text("{Fields.Ordered} / {Fields.Available}").Id("Stock").Bounds(47, 0, 26, 6)
                    .Text("Code.PriceCategory({Fields.UnitPrice})").Id("PriceCategory").Bounds(47, 6, 31, 6).Font("Arial", 9)
                    .Text(StatusExpression).Id("ShippingStatus").Bounds(76, 0, 24, 6)
                    .Text("{" + Gross + ":C}").Id("LineGross").Bounds(100, 0, 22, 6).AlignRight()
                    .Text("{" + Share + ":C}").Id("DiscountShare").Bounds(123, 0, 24, 6).AlignRight()
                    .Text(PayableExpression).Id("Payable").Bounds(148, 0, 34, 6).AlignRight())
                .Footer(footer => footer.Height(11)
                    .Text("Order total  {Sum(" + Net + ", 'Group'):C}").Id("OrderTotal")
                        .Bounds(75, 1, 107, 7).AlignRight().Bold().Color(Ink)))
            .Build();
    }

    private static string ReadModule(string fileName)
    {
        using var source = typeof(Sample28_OrderScripts).Assembly.GetManifestResourceStream("OrderScripts." + fileName)
            ?? throw new InvalidOperationException($"Missing order script module '{fileName}'.");
        using var reader = new StreamReader(source);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
