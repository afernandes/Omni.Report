using Reporting.Authoring;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Paper;

namespace Reporting.Samples.PropertyEditors;

public sealed class OrderTemplateProvider : IReportTemplateProvider
{
    public IEnumerable<ReportDefinition> Templates =>
        [new ReportBlueprint("A5", ReportTemplate.Blank, new PageSetup(PaperSize.A5)).Build([])];
}
