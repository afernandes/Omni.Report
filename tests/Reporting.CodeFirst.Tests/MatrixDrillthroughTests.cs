using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class MatrixDrillthroughTests
{
    [Fact]
    public async Task Prepare_MixedMissingAndEmptyIntersections_ExposesOnlyUnambiguousTypedTargets()
    {
        var rows = new[]
        {
            new { Product = "Same", Period = "Jan", Store = (int?)7 },
            new { Product = "Same", Period = "Jan", Store = (int?)7 },
            new { Product = "Mixed", Period = "Jan", Store = (int?)7 },
            new { Product = "Mixed", Period = "Jan", Store = (int?)8 },
            new { Product = "Missing", Period = "Feb", Store = (int?)null }
        };
        var report = ReportBuilder.Create("Scope")
            .DataSource("Sales", rows)
            .Detail(b => b.Height(10)
                .Tablix(t => t.DataSet("Sales").RowGroup("Fields.Product").ColumnGroup("Fields.Period")
                    .Measure("Rows", "Fields.Product", TablixAggregation.Count).RowSubtotals().ColumnSubtotals())
                .At(0, 0).Size(170, 10)
                .Drillthrough("Detail", new("Store", "Fields.Store"), new("Product", "Fields.Product"),
                    new("Period", "Fields.Period"), new("Ignore", "Fields.Unknown", Omit: true)))
            .Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition, DataSources = report.DataSources
        });
        using var pages = prepared.OpenPages();
        var cell = Assert.Single(pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>(),
            text => text.Drillthrough is not null);
        Assert.Equal(2m, cell.SemanticValue);
        var target = cell.Drillthrough!;
        Assert.Equal("Detail", target.ReportName);
        Assert.Equal(7, Assert.IsType<int>(target.Parameters["Store"]));
        Assert.Equal("Same", target.Parameters["Product"]);
        Assert.Equal("Jan", target.Parameters["Period"]);
        Assert.Equal(3, target.Parameters.Count);
    }
}
