using System.Globalization;
using Reporting.Components;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Samples.ExpiryBadge;

[ReportComponent("sample.expiry-badge", "Expiry badge", "calendar")]
[TextStyled]
public sealed record ExpiryBadgeElement : RotatableReportComponentElement
{
    protected override bool AllowFreeRotation => true;

    public ExpiryBadgeElement()
    {
        Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(64), Unit.FromMm(12));
        Style = Style.Default with
        {
            Border = Border.Uniform(BorderLineStyle.Solid, Unit.FromPoint(1), Color.FromHex("#334155")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Middle
        };
    }

    [PropertyGrid(Category = "Expiry badge", Label = "Expires on", Order = 1)]
    public DateOnly? ExpiresOn { get; init; }

    [PropertyGrid(Category = "Expiry badge", Label = "Date format", Order = 2)]
    public BadgeDateFormat DateFormat { get; init; }

    [PropertyGrid(Category = "Expiry badge", Label = "Show caption", Order = 3)]
    public bool ShowCaption { get; init; } = true;

    public override ReportElement CreateVisual(CultureInfo culture)
    {
        var format = DateFormat switch
        {
            BadgeDateFormat.Short => "d",
            BadgeDateFormat.Long => "D",
            _ => "yyyy-MM-dd"
        };
        var date = ExpiresOn?.ToString(format, culture) ?? "—";
        return new LabelElement { Text = ShowCaption ? $"Expires: {date}" : date };
    }
}
