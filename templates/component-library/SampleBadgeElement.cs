using System.Globalization;
using Reporting.Components;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;

namespace ReportComponentLibrary;

[ReportComponent("vendor.sample-badge", "SampleBadge", "calendar")]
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
