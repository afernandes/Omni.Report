using System.Globalization;
using Reporting.Layout.Internal;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class TemporalPropertyBindingTests
{
    [Fact]
    public void Apply_OffsetParameter_UsesItsLocalDateAndTime()
    {
        var original = new TemporalPropertiesElement();
        var timestamp = new DateTimeOffset(2026, 3, 12, 23, 45, 0, TimeSpan.FromHours(-3));
        var date = (TemporalPropertiesElement)PropertyPathBinder.Apply(original, "Date", timestamp, CultureInfo.InvariantCulture);
        var time = (TemporalPropertiesElement)PropertyPathBinder.Apply(date, "Time", timestamp, CultureInfo.InvariantCulture);
        Assert.Equal(new DateOnly(2026, 3, 12), time.Date);
        Assert.Equal(new TimeOnly(23, 45), time.Time);
        Assert.Null(original.Date);
    }

    [Fact]
    public void Apply_OffsetString_PreservesTheOffset()
    {
        var result = (TemporalPropertiesElement)PropertyPathBinder.Apply(new TemporalPropertiesElement(), "Timestamp",
            "2026-03-12T23:45:00-03:00", CultureInfo.InvariantCulture);
        Assert.Equal(TimeSpan.FromHours(-3), result.Timestamp.Offset);
        Assert.Equal(23, result.Timestamp.Hour);
    }

    [Fact]
    public void Apply_InvalidDate_KeepsTheLiteral()
    {
        var original = new TemporalPropertiesElement { Date = new DateOnly(2026, 3, 1) };
        Assert.Same(original, PropertyPathBinder.Apply(original, "Date", "not a date", CultureInfo.InvariantCulture));
    }
}
