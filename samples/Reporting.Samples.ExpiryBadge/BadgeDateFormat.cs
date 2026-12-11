using System.ComponentModel;

namespace Reporting.Samples.ExpiryBadge;

public enum BadgeDateFormat
{
    [Description("ISO date")]
    Iso,
    [Description("Local short date")]
    Short,
    [Description("Local long date")]
    Long
}
