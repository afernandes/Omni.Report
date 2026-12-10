using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class BandExpressionTestTests
{
    [Fact]
    public async Task TestExpressionAsync_ProviderFailure_IdentifiesSourceWithoutSimulatingRows()
    {
        static IEnumerable<int> ReadSales()
        {
            yield return 1;
            throw new InvalidOperationException("Provider stopped.");
        }
        var report = ReportBuilder.Create("Sales").DataSource("Sales", ReadSales()).DetailDataSet("Sales")
            .Detail(b => b.Height(10).Text("Amount").At(0, 0).Size(60, 8)).Build();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var failure = await Assert.ThrowsAsync<ExpressionSourceReadException>(() => new ReportPaginator()
            .TestExpressionAsync(request, report.Definition.Detail.Elements[0].Id, "1"));
        Assert.Equal("Sales", failure.SourceName);
    }

    [Fact]
    public async Task TestExpressionAsync_RawNullAndTwoPassPageTotal_UsesFinalContext()
    {
        var report = ReportBuilder.Create("Pages")
            .DataSource("Sales", new[] { new { Amount = (decimal?)null } })
            .DetailDataSet("Sales")
            .Detail(b => b.Height(10).Text("{Fields.Amount}").At(0, 0).Size(60, 8))
            .Build();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        string id = report.Definition.Detail.Elements[0].Id;
        var paginator = new ReportPaginator();
        var nullValue = await paginator.TestExpressionAsync(request, id, "{Fields.Amount:N2}", template: true);
        var pages = await paginator.TestExpressionAsync(request, id, "{Page.Number}/{Page.Total}", template: true);
        Assert.Single(nullValue.Records);
        Assert.Null(nullValue.Value);
        Assert.False(nullValue.EmptyRegion);
        Assert.Equal("1/1", pages.Value);
        Assert.Single(pages.Records);
    }

    [Fact]
    public async Task TestExpressionAsync_MasterMatrix_UsesRenderedTotalsAndPreservesEmptyMaster()
    {
        var report = Sample23_StoreSalesMatrix.Build();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var matrix = Assert.Single(report.Definition.Detail.Elements.OfType<TablixElement>());
        var paginator = new ReportPaginator();
        var rendered = await report.PaginateAsync();
        var printed = rendered.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>()
            .Where(p => p.SourceElementId == matrix.Id).Select(p => p.Text).ToArray();

        var central = await paginator.TestExpressionAsync(request, matrix.Id, "Fields.Amount", measureIndex: 0);
        var north = await paginator.TestExpressionAsync(request, matrix.Id, "Fields.Amount", 1, measureIndex: 0);
        var west = await paginator.TestExpressionAsync(request, matrix.Id, "Fields.Amount", 2, measureIndex: 0);
        Assert.Equal(3, central.Records.Count);
        Assert.Contains("Stores.Id = 2", north.Records[1]);
        Assert.Equal("20,00", central.Value);
        Assert.Equal("31,50", north.Value);
        Assert.Contains(central.Value, printed);
        Assert.Contains(north.Value, printed);
        Assert.True(west.EmptyRegion);
    }

    [Fact]
    public async Task PaginateAsync_ConcurrentRegistries_IsolatesFunctionsAndSharesPreviewSemantics()
    {
        static decimal Net(decimal gross, decimal discount) => gross - discount;
        var report = ReportBuilder.Create("Amounts")
            .UseFunctions(f => f.Register("NetAmount", Net))
            .DataSource("Sales", new[] { new { Gross = 24m, Discount = 4m } })
            .DetailDataSet("Sales")
            .Detail(b => b.Height(10).Text("{Code.NetAmount(Fields.Gross, Fields.Discount)}").At(0, 0).Size(60, 8))
            .Build();
        var rendered = await report.PaginateAsync();
        Assert.Contains(rendered.Pages[0].Primitives.OfType<DrawTextPrimitive>(), p => p.Text == "20");

        var paginator = new ReportPaginator();
        var element = report.Definition.Detail.Elements[0];
        Task<ExpressionTestResult> Test(ExpressionFunctionRegistry? functions) =>
            paginator.TestExpressionAsync(new PaginationRequest
            {
                Definition = report.Definition, DataSources = report.DataSources, Functions = functions,
                CodeFunctionResolver = (_, _) => 42
            }, element.Id, "Code.NetAmount(Fields.Gross, Fields.Discount)");
        var results = await Task.WhenAll(Test(report.Functions), Test(null));
        Assert.Equal("20", results[0].Value);
        Assert.Equal("42", results[1].Value);
    }
}
