using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Reporting.Elements;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class MasterMatrixTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("Sales")]
    public async Task PaginateAsync_RelatedMatrix_PrintsEachMasterAndPreservesTheConsolidatedTotal(string? dataset)
    {
        var report = CreateReport("StoreSales", dataset);
        var result = await report.PaginateAsync();
        var cells = result.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().ToArray();

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new[] { "Store: Central", "Store: North", "Store: West" },
            cells.Where(c => c.Text.StartsWith("Store:")).Select(c => c.Text));
        Assert.Equal(new[] { 20m, 31.50m, 51.50m }, cells.Select(c => c.SemanticValue).OfType<decimal>());
        Assert.Single(cells, c => c.Text == "No sales");
    }

    [Theory]
    [InlineData("Unknown", "Sales", "Id", "StoreId", true)]
    [InlineData("StoreSales", "Stores", "Id", "StoreId", true)]
    [InlineData("StoreSales", "Sales", "Missing", "StoreId", false)]
    [InlineData("StoreSales", "Sales", "Id", "Missing", false)]
    public async Task PaginateAsync_UnusableBinding_KeepsMastersAndReturnsNoChildRows(
        string relation, string dataset, string parentField, string childField, bool invalidDefinition)
    {
        var report = CreateReport(relation, dataset, parentField, childField);
        var result = await report.PaginateAsync();
        var cells = result.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().ToArray();

        Assert.Equal(invalidDefinition, result.Diagnostics.Any(d => d.Code == "ORL027"));
        Assert.Equal(3, cells.Count(c => c.Text == "No sales"));
        Assert.Equal(new[] { 51.50m }, cells.Select(c => c.SemanticValue).OfType<decimal>());
    }

    [Fact]
    public async Task PaginateAsync_NullKeys_DoNotJoinUnassignedSalesToAnUnassignedStore()
    {
        var report = ReportBuilder.Create("Unassigned")
            .DataSource("Stores", new[] { new { Id = (int?)null } })
            .DataSource("Sales", new[] { new { StoreId = (int?)null, Amount = 75m } })
            .Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")
            .DetailDataSet("Stores")
            .Detail(d => d.Tablix(t => t.MasterRelation("StoreSales").RowGroup("Fields.StoreId")
                .ColumnGroup("Fields.StoreId").Measure("Amount", "Fields.Amount").NoRowsMessage("No sales"))
                .At(0, 0).Size(100, 10)).Build();

        var cells = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>();
        Assert.Equal("No sales", Assert.Single(cells).Text);
    }

    [Fact]
    public async Task PaginateAsync_AdjacentFloatingPointKeys_KeepStoreSalesSeparate()
    {
        double first = 1d;
        double next = Math.BitIncrement(first);
        var report = ReportBuilder.Create("Distinct store keys")
            .DataSource("Stores", new[] { new { Id = first }, new { Id = next } })
            .DataSource("Sales", new[] { new { StoreId = first, Amount = 8m }, new { StoreId = next, Amount = 11m } })
            .Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")
            .DetailDataSet("Stores")
            .Detail(d => d.Tablix(t => t.MasterRelation("StoreSales").RowGroup("'Sales'").ColumnGroup("'Jan'")
                .Measure("Revenue", "Fields.Amount")).At(0, 0).Size(100, 10))
            .Build();

        var cells = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>();
        Assert.Equal(new[] { 8m, 11m }, cells.Select(c => c.SemanticValue).OfType<decimal>());
    }

    [Fact]
    public async Task PrepareAsync_MatrixSpanningPages_KeepsTilesWithinTheirMaster()
    {
        var sales = Enumerable.Range(1, 36).Select(i => new
        {
            StoreId = i <= 18 ? 1 : 2,
            Product = $"Product {i:00}",
            Month = "Jan",
            Amount = (decimal)i
        });
        var report = ReportBuilder.Create("Store pages")
            .Page(p => p.CustomPaper("Small", 100, 65).Margins(4))
            .DataSource("Stores", new[] { new { Id = 1 }, new { Id = 2 } })
            .DataSource("Sales", sales)
            .Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")
            .DetailDataSet("Stores")
            .Detail(d => d.Text("Store {Fields.Id}").At(0, 0).Size(70, 5)
                .Tablix(t => t.MasterRelation("StoreSales").RowGroup("Fields.Product").ColumnGroup("Fields.Month")
                    .Measure("Revenue", "Fields.Amount")).At(0, 6).Size(90, 10))
            .Build();

        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
        Assert.True(prepared.PageCount > 2);
        var text = Enumerable.Range(0, prepared.PageCount).SelectMany(i => prepared.GetPage(i).Primitives)
            .OfType<DrawTextPrimitive>().Select(c => c.Text)
            .Where(t => t.StartsWith("Store ") || t.StartsWith("Product ")).ToArray();
        var expected = new[] { "Store 1" }.Concat(sales.Take(18).Select(s => s.Product))
            .Append("Store 2").Concat(sales.Skip(18).Select(s => s.Product));
        Assert.Equal(expected, text);
    }

    [Fact]
    public async Task PaginateAsync_FormattedMeasure_UsesEachMasterAggregateAndKeepsItsNumericValue()
    {
        var source = CreateReport("StoreSales", "Sales");
        var detail = source.Definition.Detail;
        var matrix = Assert.Single(detail.Elements.OfType<TablixElement>());
        var formatted = matrix with
        {
            Cells = new(matrix.Cells.Select(cell => cell.Content is TextBoxElement box
                ? cell with
                {
                    Content = box with
                    {
                        TextRuns = new([new TextRun("Fields.Value", new Style(Format: "0.00"))
                        {
                            Kind = TextRunKind.Expression, AddStyle = FontStyle.Bold
                        }])
                    }
                }
                : cell))
        };
        var report = new Report(source.Definition with
        {
            Detail = detail with { Elements = new([formatted]) }
        }, source.DataSources);

        var result = await report.PaginateAsync();
        var cells = result.Pages.SelectMany(page => page.Primitives).OfType<DrawTextPrimitive>()
            .Where(cell => cell.Lines.Count > 0).ToArray();
        Assert.Equal(new[] { 20m, 31.50m }, cells.Select(cell => cell.SemanticValue).OfType<decimal>());
        Assert.All(cells, cell =>
        {
            Assert.NotEmpty(cell.Text);
            Assert.True(cell.Lines[0].Fragments[0].Style.Font.Style.HasFlag(FontStyle.Bold));
        });
    }

    [Fact]
    public void Save_RelatedMatrix_ReportsTheRdlLossBeforeWritingInStrictMode()
    {
        var report = CreateReport("StoreSales", "Sales");
        var exporter = new RdlExporter { StrictMode = true };
        using var output = new MemoryStream();

        Assert.Throws<RdlMigrationException>(() => exporter.Save(report.Definition, output));
        Assert.Contains(exporter.Warnings, warning => warning.Contains("master relation 'StoreSales'"));
        Assert.Equal(0, output.Length);
    }

    private static Report CreateReport(string relation, string? dataset, string parentField = "Id", string childField = "StoreId")
    {
        var builder = ReportBuilder.Create("Store sales")
            .DataSource("Stores", new[] { new { Id = 1, Name = "Central" }, new { Id = 2, Name = "North" }, new { Id = 3, Name = "West" } })
            .DataSource("Sales", new[]
            {
                new { StoreId = 1L, Amount = 11.25m, Visible = true },
                new { StoreId = 2L, Amount = 31.50m, Visible = true },
                new { StoreId = 1L, Amount = 8.75m, Visible = true },
                new { StoreId = 2L, Amount = 500m, Visible = false }
            })
            .DataSourceFilter("Fields.Visible")
            .Relation("Other", "Stores", "Name", "Sales", "StoreId")
            .Relation("StoreSales", "Stores", parentField, "Sales", childField)
            .DetailDataSet("Stores");
        return builder.Detail(d => d.Text("Store: {Fields.Name}").At(0, 0).Size(100, 5)
                .Tablix(t =>
                {
                    if (dataset is not null) t.DataSet(dataset);
                    t.MasterRelation(relation).RowGroup("'Sales'").ColumnGroup("'Jan'")
                        .Measure("Revenue", "Fields.Amount").NoRowsMessage("No sales");
                }).At(0, 6).Size(100, 10))
            .ReportFooter(f => f.Tablix(t => t.DataSet("Sales").RowGroup("'Sales'").ColumnGroup("'Jan'")
                .Measure("Revenue", "Fields.Amount")).At(0, 0).Size(100, 10))
            .Build();
    }
}
