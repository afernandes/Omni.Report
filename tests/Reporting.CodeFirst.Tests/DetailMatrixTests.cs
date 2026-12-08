using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class DetailMatrixTests
{
    [Theory]
    [InlineData(null, 1)]
    [InlineData("Stores", 2)]
    [InlineData("Empty", 0)]
    public async Task PrepareAsync_DetailWithMatrix_UsesIndependentDataSets(string? detailDataSet, int occurrences)
    {
        var report = ReportBuilder.Create("Sales summary")
            .DataSource("Stores", new[] { new { Id = 1 }, new { Id = 2 } })
            .DataSource("Empty", Array.Empty<int>())
            .DataSource("Sales", new[]
            {
                new { Store = "Central", Month = "Jan", Amount = 11.25m },
                new { Store = "Central", Month = "Jan", Amount = 8.75m },
                new { Store = "North", Month = "Jan", Amount = 31.50m }
            })
            .DetailDataSet(detailDataSet)
            .Detail(d => d.Height(20)
                .Label("Sales summary").At(0, 0).Size(100, 5)
                .Tablix(t => t.DataSet("Sales").RowGroup("Fields.Store").ColumnGroup("Fields.Month")
                    .Measure("Revenue", "Fields.Amount")).At(0, 6).Size(120, 10))
            .Build();

        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            PrimaryDataSource = "Stores"
        });
        var cells = Enumerable.Range(0, prepared.PageCount).SelectMany(i => prepared.GetPage(i).Primitives)
            .OfType<DrawTextPrimitive>().ToArray();

        Assert.Equal(occurrences, cells.Count(c => c.Text == "Sales summary"));
        Assert.Equal(occurrences, cells.Count(c => Equals(c.SemanticValue, 20m)));
        Assert.Equal(occurrences, cells.Count(c => Equals(c.SemanticValue, 31.50m)));
    }

    [Fact]
    public async Task PaginateAsync_StaticDetailWithoutRegisteredData_PrintsOnce()
    {
        var report = ReportBuilder.Create("Cover")
            .Detail(d => d.Label("Annual review").At(0, 0).Size(100, 8))
            .Build();

        var pages = await report.PaginateAsync();
        var labels = pages.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>();
        Assert.Single(labels, label => label.Text == "Annual review");
    }
}
