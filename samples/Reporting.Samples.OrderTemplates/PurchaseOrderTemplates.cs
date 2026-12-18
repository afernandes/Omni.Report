using Reporting.Authoring;
using Reporting.CodeFirst;

namespace Reporting.Samples.OrderTemplates;

/// <summary>Ready A5 purchase form with native editable elements only.</summary>
public sealed class PurchaseOrderTemplates : IReportTemplateProvider
{
    public IEnumerable<ReportStarter> Templates =>
        [new(new("purchasing.order", "Order form", "Orders", "Printable A5 order form.", "Purchasing", ReportTemplate.Invoice), Build)];

    public static ReportDefinition Build() => ReportBuilder.Create(OrderText.Get("Order"))
        .Page(page => page.A5().Margins(10))
        .ReportHeader(header => header.Height(30)
            .Label(OrderText.Get("Order")).At(0, 0).Size(128, 11).FontSize(17).Bold()
            .Label(OrderText.Get("Supplier")).At(0, 14).Size(128, 8)
            .Line().From(0, 23).To(127, 23))
        .Detail(detail =>
        {
            detail.Height(112)
                .Label(OrderText.Get("Item")).At(0, 0).Size(92, 7).Bold()
                .Label(OrderText.Get("Quantity")).At(92, 0).Size(35, 7).Bold().AlignRight();
            for (int y = 8; y <= 108; y += 10)
                detail.Line().From(0, y).To(127, y);
        })
        .ReportFooter(footer => footer.Height(14)
            .Label(OrderText.Get("Approval")).At(0, 4).Size(127, 8))
        .Build().Definition;
}
