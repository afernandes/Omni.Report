using System.Globalization;
using Reporting.Components;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;

namespace ReportComponentLibrary;

// Replace SampleBadgeIcon.svg to change the icon. The catalog name is the fallback.
[ReportComponent("vendor.sample-badge", "SampleBadge", "layers")]
[TextStyled]
public sealed record SampleBadgeElement : ReportComponentElement
{
    public SampleBadgeElement()
    {
        Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(64), Unit.FromMm(12));
    }

    [PropertyGrid(Category = "SampleBadge", Label = "Caption")]
    public string Caption { get; init; } = "SampleBadge";

    public override ReportElement CreateVisual(CultureInfo culture) =>
        new LabelElement { Text = Caption };
}
