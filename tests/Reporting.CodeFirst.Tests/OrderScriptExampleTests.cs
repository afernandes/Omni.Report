using System.Globalization;
using Reporting.Expressions.Scripting;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Samples.CodeFirst.Reports.OrderScripts;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class OrderScriptExampleTests
{
    [Fact]
    public async Task PaginateAsync_ReopenedSample_ReconcilesEveryOrderAndPreservesPricePrecision()
    {
        var catalog = Sample28_OrderScripts.Build();
        var serializer = new RepxSerializer();
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(Sample28_OrderScripts.Build().Definition));
        var host = new OrderScriptExecutionHost(() => true, catalog.Definition);
        using var run = host.Open(reopened, default);
        var request = new PaginationRequest
        {
            Definition = reopened, DataSources = catalog.DataSources, ReportScriptResolver = run.Invoke
        };
        var paginator = new ReportPaginator();
        var report = await paginator.PaginateAsync(request);
        var text = Assert.Single(report.Pages).Primitives.OfType<DrawTextPrimitive>().ToArray();
        string[] Values(string id) => text.Where(p => p.SourceElementId == id).Select(p => p.Text).ToArray();
        static string Money(decimal value) => value.ToString("C", CultureInfo.GetCultureInfo("pt-BR"));

        Assert.Equal(["Ready", "Partial", "Backorder", "Ready", "Ready", "Ready"], Values("ShippingStatus"));
        Assert.Equal(new[] { 0.02m, 0.01m, 0.02m, 0m, 0m, 0m }.Select(Money), Values("DiscountShare"));
        Assert.Equal(new[] { 10m, 10m, 10m, 1.00m, 1.02m, 0m }.Select(Money), Values("LineGross"));
        Assert.Equal(new[] { 29.95m, 2.02m, 0m }.Select(v => "Order total  " + Money(v)), Values("OrderTotal"));
        Assert.Equal("Complimentary", Values("PriceCategory")[5]);
        Assert.Equal("Unit price " + Money(2.50m), Values("UnitPrice")[0]);
        Assert.EndsWith("1,005", Values("UnitPrice")[3]);
        Assert.EndsWith("1,015", Values("UnitPrice")[4]);
        foreach (int index in new[] { 0, 1 })
        {
            var test = await paginator.TestExpressionAsync(request, "Payable", Sample28_OrderScripts.PayableExpression, index);
            Assert.Equal("Payable " + Money(index == 0 ? 9.98m : 9.99m), test.Value);
        }
    }

    [Fact]
    public void Open_ChangedLayoutOrSource_RejectsTheDefinitionBeforeCompilingCSharp()
    {
        var template = Sample28_OrderScripts.Build().Definition;
        var host = new OrderScriptExecutionHost(() => true, template);
        var edited = template.Scripts.Select(module => module.LanguageId == "CSharp"
            ? module with { Source = module.Source + "\n// Edited" } : module);
        Assert.Throws<ReportScriptExecutionException>(() => host.Open(template with { Name = "Copy" }, default));
        Assert.Throws<ReportScriptExecutionException>(() => host.Open(template with { Scripts = new(edited) }, default));
        Assert.Throws<ReportScriptExecutionException>(() => new OrderScriptExecutionHost(() => false, template).Open(template, default));
    }
}
