using Reporting.Authoring;
using Reporting.Paper;

namespace Reporting.Samples.PropertyEditors;

public sealed class OrderTemplateProvider : IReportTemplateProvider
{
    public IEnumerable<ReportStarter> Templates =>
        [new(new("office.a5", "A5", "Application templates", "Start with a blank A5 sheet.", "Office"),
            () => new ReportBlueprint("A5", ReportTemplate.Blank, new PageSetup(PaperSize.A5)).Build([]))];
}
