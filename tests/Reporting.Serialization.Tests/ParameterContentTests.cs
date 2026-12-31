using Reporting.Parameters;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class ParameterContentTests
{
    [Fact]
    public void LoadFromBytes_ParameterPresentation_PreservesStableKeyAndMessages()
    {
        var parameter = new ReportParameter("Region", typeof(string), "Region")
        {
            PromptKey = "Parameters.Area.Prompt",
            Description = "Select a region",
            ValidationMessage = "Region required"
        };
        var report = ReportDefinition.Empty("Orders") with { Parameters = new([parameter]) };
        IReportSerializer[] serializers = [new RepxSerializer(), new RepJsonSerializer(), new OmniPackageSerializer()];
        foreach (var serializer in serializers)
        {
            var loaded = serializer.LoadFromBytes(serializer.SaveToBytes(report));
            Assert.Equal(parameter, Assert.Single(loaded.Parameters));
        }
    }
}
