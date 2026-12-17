using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Samples.CodeFirst.Reports.RichText;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample34_RichTablix
{
    public const string SourceName = "ReceiptIndex";
    public const string ReceiptTarget = "Receipt";

    public static Report Build()
    {
        var ink = Color.FromHex("#164E63");
        var cell = new Style(Font: new Font("Arial", 10), VerticalAlignment: VerticalAlignment.Middle,
            Padding: Thickness.Symmetric(3.Mm(), Unit.Zero));
        var header = cell with { ForeColor = Color.White, BackgroundColor = ink };
        return ReportBuilder.Create("Receipt index")
            .Page(p => p.CustomPaper("Index", 200, 145).Margins(10))
            .DataSource(SourceName, ReceiptOrder.All)
            .ReportHeader(h => h.Height(26)
                .Label("Receipt index").At(0, 0).Size(180, 10).Font("Arial", 16, FontStyle.Bold).Color(ink)
                .Tablix(t => t.DataSet(SourceName).TemplateRows(1, 1,
                    new(0, 0, new LabelElement { Text = "Customer" }),
                    new(0, 1, new LabelElement { Text = "Payment" }),
                    new(0, 2, new LabelElement { Text = "Document" }),
                    new(1, 0, new FormattedTextBuilder().Expression("Fields.Customer", r => r.Bold())
                        .Paragraph(p => p.Expression("Fields.Item", r => r.Italic())).Build()),
                    new(1, 1, new FormattedTextBuilder().Literal("Paid  ")
                        .Expression("Fields.Total", r => r.Format("C2").Bold())
                        .Paragraph(p => p.Expression("IIf(Fields.Discount > 0, 'Discount applied', 'Full price')",
                            r => r.Bind("Style.ForeColor", "IIf(Fields.Discount > 0, '#047857', '#475569')"))).Build()),
                    new(1, 2, new FormattedTextBuilder().Template("Open receipt #{Fields.Id}",
                        r => r.Color(ink).Underline().Action(ElementAction.ToDrillthrough(ReceiptTarget,
                            new DrillthroughParameter("Id", "Fields.Id")))).Build()))
                    .RowHeights(10, 17)
                    .StyleCell(0, 0, header).StyleCell(0, 1, header).StyleCell(0, 2, header)
                    .StyleCell(1, 0, cell).StyleCell(1, 1, cell).StyleCell(1, 2, cell))
                .At(0, 15).Size(180, 11))
            .Detail(d => d.Height(0)).Build();
    }
}
