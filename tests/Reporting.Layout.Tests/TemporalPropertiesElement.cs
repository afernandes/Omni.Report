using Reporting.Elements;

namespace Reporting.Layout.Tests;

internal sealed record TemporalPropertiesElement : ReportElement
{
    public DateOnly? Date { get; init; }
    public TimeOnly? Time { get; init; }
    public DateTimeOffset Timestamp { get; init; }
}
