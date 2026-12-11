using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class ReportScriptScopeTests
{
    [Fact]
    public async Task PaginateAsync_InlineChild_CannotInvokeParentReportScript()
    {
        var bounds = new Rectangle(0.Mm(), 0.Mm(), 50.Mm(), 10.Mm());
        var child = ReportDefinition.Empty("Child") with
        {
            Detail = new DetailBand(10.Mm(), EquatableArray.Create<ReportElement>(
                new TextBoxElement { Bounds = bounds, Expression = "Code.PrivateLabel(1)" }))
        };
        var parent = ReportDefinition.Empty("Parent") with
        {
            Detail = new DetailBand(10.Mm(), EquatableArray.Create<ReportElement>(
                new SubreportElement { Bounds = bounds, InlineDefinition = child }))
        };
        int calls = 0;
        var request = new PaginationRequest
        {
            Definition = parent,
            DataSources = new DataSourceRegistry(),
            ReportScriptResolver = (_, _) => ++calls
        };
        await Assert.ThrowsAsync<ExpressionEvaluationException>(() => new ReportPaginator().PaginateAsync(request));
        Assert.Equal(0, calls);
    }
}
