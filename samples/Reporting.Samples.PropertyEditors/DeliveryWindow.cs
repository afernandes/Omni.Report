using System.ComponentModel;
using Reporting.Elements;
using Reporting.Metadata;

namespace Reporting.Samples.PropertyEditors;

/// <summary>Two nullable dates with the same CLR type and different editing requirements.</summary>
public sealed record DeliveryWindow : ReportElement
{
    [Category("Delivery window"), DisplayName("Starts on")]
    public DateOnly? StartsOn { get; init; }

    [PropertyGrid(Category = "Delivery window", Label = "Expires on", Order = 2)]
    public DateOnly? ExpiresOn { get; init; }
}
