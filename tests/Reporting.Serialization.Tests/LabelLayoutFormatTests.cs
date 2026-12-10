using Reporting.Bands;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class LabelLayoutFormatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_LabelStock_RoundTripsOptionalDimensions(bool xml)
    {
        IReportSerializer serializer = xml ? new RepxSerializer() : new RepJsonSerializer();
        var original = new ReportDefinition("Labels", PageSetup.A4Portrait, DetailBand.Empty);
        var labels = new LabelLayout(42.Mm(), 3.Mm());
        var report = original with { PageSetup = original.PageSetup with { Labels = labels } };
        Assert.Equal(report, serializer.LoadFromBytes(serializer.SaveToBytes(report)));
        Assert.Null(serializer.LoadFromBytes(serializer.SaveToBytes(original)).PageSetup.Labels);
    }
}
