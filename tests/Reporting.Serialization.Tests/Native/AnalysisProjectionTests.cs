using Reporting.Data;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class AnalysisProjectionTests
{
    [Fact]
    public void Save_AnalysisConfiguration_RoundTripsOrderedColumnsInAllNativeFormats()
    {
        var definition = Fixtures.MinimalReport() with
        {
            Analysis = new AnalysisProjection("Items", "Rows",
                new([new AnalysisColumn("Name", "Fields.Name"), new AnalysisColumn("Value", "Fields.Price * 2", AnalysisValueType.Number, "C2")]))
        };
        IReportSerializer[] formats = [new OmniJsonSerializer(), new OmniPackageSerializer(), new RepxSerializer(), new RepJsonSerializer()];
        foreach (var format in formats)
        {
            Assert.Equal(definition.Analysis, format.LoadFromBytes(format.SaveToBytes(definition)).Analysis);
        }
    }
}
