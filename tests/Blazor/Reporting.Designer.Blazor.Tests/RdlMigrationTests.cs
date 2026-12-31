using System.Text;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class RdlMigrationTests
{
    [Fact]
    public void LoadRdl_UnsupportedFilter_PreservesTheActiveReportOnRejection()
    {
        var state = new DesignerState { RdlAdapter = new Reporting.Serialization.RdlAdapter() };
        var original = state.Report;
        var bytes = Encoding.UTF8.GetBytes("""
            <Report><DataSets><DataSet Name="Sales"><Filters><Filter>
              <FilterExpression>=Fields!Amount.Value</FilterExpression><Operator>BottomN</Operator>
              <FilterValues><FilterValue>4</FilterValue></FilterValues>
            </Filter></Filters></DataSet></DataSets></Report>
            """);
        Assert.Throws<RdlMigrationException>(() => state.LoadRdl(bytes, true));
        Assert.Same(original, state.Report);
        Assert.Contains("BottomN", state.LoadRdl(bytes, false));
    }
}
