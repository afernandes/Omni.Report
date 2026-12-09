using System.Diagnostics.Tracing;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.Expressions.Roslyn.Tests;

public class RoslynTrustTests
{
    [Fact]
    public async Task PaginateAsync_AlternatingTrustedAndDefaultRequests_OnlyTrustedRequestRunsCode()
    {
        var report = ReportBuilder.Create("Delivery")
            .Page(page => page.A4())
            .Detail(detail => detail.Height(8).Text("{Code.DeliveryStatus()}").At(0, 0).Size(80, 8))
            .Build();
        var paginator = new ReportPaginator();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };

        async Task<string[]> ReadText(PaginationRequest execution) =>
            (await paginator.PaginateAsync(execution)).Pages.SelectMany(page => page.Primitives)
                .OfType<DrawTextPrimitive>().Select(text => text.Text).ToArray();

        const string expected = "Shipment confirmed";
        await Assert.ThrowsAsync<ExpressionEvaluationException>(() => ReadText(request));
        using var evaluator = new RoslynCodeEvaluator("public string DeliveryStatus() => \"Shipment confirmed\";");
        var trusted = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            CodeFunctionResolver = evaluator.Invoke
        };
        (await ReadText(trusted)).Should().Contain(expected);
        await Assert.ThrowsAsync<ExpressionEvaluationException>(() => ReadText(request));
    }

    [Fact]
    public void CreateResolver_ExplicitActivation_EmitsWarningWithoutReportData()
    {
        using var listener = new RoslynActivationListener();
        var resolver = RoslynCode.CreateResolver("public int DoubleValue(int value) => value * 2;");
        resolver("DoubleValue", [21]).Should().Be(42);
        listener.Events.Should().Contain(e => e.EventId == 1 && e.Level == EventLevel.Warning
            && e.EventName == "EmbeddedCodeEnabled" && e.Payload != null && e.Payload.Count == 0);
    }
}
