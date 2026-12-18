using Reporting.Authoring;
using Reporting.Bands;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Samples.OrderTemplates;

/// <summary>One generator shared by the Designer and headless applications.</summary>
public sealed class SalesOrderWizard : IReportWizard
{
    public ReportTemplateDescriptor Descriptor { get; } = new("sales.order", "Order form", "Orders",
        "Build an order from selected items.", "Sales", ReportTemplate.Tabular);

    public bool RequiresNumericField => true;

    public IReadOnlyList<WizardOption> Options { get; } =
    [
        new("number", "Order number", Required: true),
        new("approval", "Include approval line", ToggleDefault: true)
    ];

    public ReportDefinition Generate(ReportBlueprint plan, ReportDefinition schema, IReadOnlyDictionary<string, string> values)
    {
        var report = plan.BuildFrom(schema);
        var width = report.PageSetup.GetColumnWidth();
        var labels = new List<ReportElement>
        {
            new LabelElement
            {
                Text = $"{plan.Name.Trim()} · {values["number"]}",
                Bounds = new(Unit.Zero, Unit.Zero, width, Unit.FromMm(9)),
                Style = new(Font: new("Arial", 14, FontStyle.Bold))
            }
        };
        var approval = bool.Parse(values["approval"]);
        if (approval)
        {
            labels.Add(new LabelElement
            {
                Text = OrderText.Get("Approval"),
                Bounds = new(Unit.Zero, Unit.FromMm(10), width, Unit.FromMm(7))
            });
        }
        return report with
        {
            ReportHeader = new ReportBand(BandKind.ReportHeader, Unit.FromMm(approval ? 20 : 11), new(labels))
        };
    }
}
