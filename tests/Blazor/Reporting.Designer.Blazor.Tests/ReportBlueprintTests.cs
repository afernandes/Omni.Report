using Reporting.Authoring;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Analysis;
using Reporting.Layout.Primitives;
using Reporting.Output.Pdf;
using Reporting.Paper;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportBlueprintTests
{
    [Theory]
    [InlineData(ReportTemplate.Blank)]
    [InlineData(ReportTemplate.Tabular)]
    [InlineData(ReportTemplate.Grouped)]
    [InlineData(ReportTemplate.Matrix)]
    [InlineData(ReportTemplate.Labels)]
    [InlineData(ReportTemplate.MasterDetail)]
    [InlineData(ReportTemplate.Thermal)]
    [InlineData(ReportTemplate.Invoice)]
    public async Task Build_EachTemplate_ReopensInAllFormatsAndProducesPdf(ReportTemplate template)
    {
        var schema = new[]
        {
            new DataSourceDefinition("Orders", Fields: new([new("Id"), new("Store"), new("Month"), new("Amount", typeof(decimal))]),
                Relations: new([new("OrderItems", "Orders", "Id", "Items", "OrderId")])),
            new DataSourceDefinition("Items", Fields: new([new("OrderId"), new("Product")]))
        };
        var page = template == ReportTemplate.Labels
            ? PageSetup.A4Portrait with { Columns = 2, ColumnSpacing = Unit.FromMm(3), Labels = new(Unit.FromMm(30), Unit.FromMm(2)) }
            : PageSetup.A4Portrait;
        var definition = new ReportBlueprint("Orders", template, page, "Orders",
            ["Store", "Month", "Amount"], "Store", "Month", "Amount", Relation: "OrderItems").Build(schema);
        var state = new DesignerState();
        state.LoadDefinition(definition);
        var registry = new DataSourceRegistry();
        static EnumerableDataSource<T> Rows<T>(string name, params T[] values) => new(name, values);
        registry.Register(Rows("Orders", new { Id = 1, Store = "Central", Month = "July", Amount = 12.50m }));
        registry.Register(Rows("Items", new { OrderId = 1, Product = "Pencil" }, new { OrderId = 2, Product = "Pen" }));
        foreach (var format in new[] { "repx", "repjson", "omnireport", "omnijson" })
        {
            var reopened = new DesignerState();
            switch (format)
            {
                case "repx": reopened.Load(state.Save()); break;
                case "repjson": reopened.LoadRepJson(state.SaveRepJson()); break;
                case "omnireport": reopened.LoadDefinition(new OmniPackageSerializer().LoadFromBytes(state.SavePackage())); break;
                case "omnijson": reopened.LoadDefinition(new OmniJsonSerializer().LoadFromBytes(state.SaveOmniJson())); break;
            }
            var model = reopened.BuildDefinition();
            Assert.Equal(page.Labels, model.PageSetup.Labels);
            Assert.DoesNotContain(new ReportAnalyzer().Analyze(model), issue => issue.Severity == IssueSeverity.Error);
            using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest { Definition = model, DataSources = registry });
            Assert.True(prepared.PageCount > 0);
            var content = prepared.GetPage(0).Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).ToArray();
            if (template != ReportTemplate.Blank) Assert.Contains(content, text => text.Contains("Central"));
            if (template == ReportTemplate.MasterDetail)
            {
                Assert.Contains("Pencil", content);
                Assert.DoesNotContain("Pen", content);
            }
            using var output = new MemoryStream();
            new SkiaPdfExporter().Export(prepared.ToRenderedReport(), output);
            Assert.True(output.ToArray().AsSpan().StartsWith("%PDF"u8));
        }
    }

    private static EnumerableDataSource<T> Source<T>(string name, params T[] rows) => new(name, rows);

    private static async Task<string[]> RenderAsync(ReportDefinition definition, DataSourceRegistry registry)
    {
        var state = new DesignerState();
        state.LoadDefinition(definition);
        var model = new OmniPackageSerializer().LoadFromBytes(state.SavePackage());
        Assert.Equal(definition.Groups.Count, model.Groups.Count);
        Assert.Equal(definition.Detail.SortExpressions.Count, model.Detail.SortExpressions.Count);
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest { Definition = model, DataSources = registry });
        return prepared.GetPage(0).Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).ToArray();
    }

    [Fact]
    public async Task Build_RelatedOrders_KeepsChildColumnsAndHidesLinkFields()
    {
        var schema = new DataSourceDefinition[]
        {
            new("Orders", Fields: new([new("Id"), new("Customer")]),
                Relations: new([new("Lines", "Orders", "Id", "Items", "OrderId")])),
            new("Items", Fields: new([new("OrderId"), new("Product"), new("Price", typeof(decimal))]),
                CalculatedFields: new([new("Extended", "Fields.Price * 2", typeof(decimal))]))
        };
        var registry = new DataSourceRegistry();
        registry.Register(Source("Orders", new { Id = 101, Customer = "First" }, new { Id = 102, Customer = "Second" }, new { Id = 103, Customer = "Third" }));
        registry.Register(Source("Items", new { OrderId = 102, Product = "Cake", Price = 4m }, new { OrderId = 101, Product = "Bread", Price = 3m }));
        var model = ReportBlueprint.Suggest("Orders", ReportTemplate.MasterDetail, PageSetup.A4Portrait, schema[0])
            .WithColumns(new BlueprintColumn("Customer"))
            .WithItems("Lines", new("Product", "Item"), new("Extended", "Value", "0"))
            .WithRowCount().Build(schema);
        var text = await RenderAsync(model, registry);
        Assert.Equal(new[] { "First", "Bread", "6", "Second", "Cake", "8", "Third" },
            text.Where(s => s is "First" or "Bread" or "6" or "Second" or "Cake" or "8" or "Third").ToArray());
        Assert.Contains("Item", text);
        Assert.DoesNotContain("101", text);
        Assert.Contains("Total: 3", text);
    }

    [Theory]
    [InlineData("rows", "3", "2")]
    [InlineData("values", "2", "1")]
    [InlineData("sum", "7.00", "3.00")]
    public async Task Build_NestedGroups_PreservesScopesAndSortPriority(string operation, string grand, string outer)
    {
        var source = new DataSourceDefinition("Sales", Fields: new([new("Region"), new("Store"), new("Amount", typeof(decimal?))]));
        var registry = new DataSourceRegistry();
        registry.Register(Source("Sales", new { Region = "East", Store = "A", Amount = (decimal?)3m },
            new { Region = "West", Store = "C", Amount = (decimal?)4m }, new { Region = "East", Store = "B", Amount = (decimal?)null }));
        var plan = ReportBlueprint.Suggest("Sales", ReportTemplate.Grouped, PageSetup.A4Portrait, source)
            .WithColumns(new BlueprintColumn("Amount", "Price", "0", 32, Reporting.Styling.HorizontalAlignment.Right))
            .GroupBy(new("Region"), new("Store", true)).OrderBy(new("Store"), new("Amount"));
        var definition = (operation == "rows" ? plan.WithRowCount() : plan.WithTotal("Amount", operation == "values")).Build([source]);
        Assert.Equal(3, definition.Detail.SortExpressions.Count);
        var text = (await RenderAsync(definition, registry)).Select(s => s.Replace(',', '.')).ToArray();
        Assert.Equal(new[] { "East", "B", "A", "West", "C" }, text.Where(s => s is "East" or "West" or "A" or "B" or "C").ToArray());
        var totals = text.Where(s => s.StartsWith("Total: ", StringComparison.Ordinal)).ToArray();
        Assert.Equal(6, totals.Length);
        Assert.Equal("Total: " + outer, totals[2]);
        Assert.Equal("Total: " + grand, totals[5]);
    }

    [Fact]
    public async Task Build_FilteredMatrix_AppliesBothFiltersAfterReopening()
    {
        var source = new DataSourceDefinition("Sales", Fields: new([
            new("Store"), new("Month"), new("Amount", typeof(decimal))]), FilterExpression: "Fields.Amount > 2");
        var plan = ReportBlueprint.Suggest("Revenue", ReportTemplate.Matrix, PageSetup.A4Portrait, source)
            with
        { Filter = "Fields.Amount < 20" };
        var registry = new DataSourceRegistry();
        registry.Register(Source("Sales", new { Store = "Low", Month = "March", Amount = 1m },
            new { Store = "Mid", Month = "March", Amount = 15m }, new { Store = "High", Month = "March", Amount = 21m }));
        var text = await RenderAsync(plan.Build([source]), registry);
        Assert.Contains("Mid", text);
        Assert.DoesNotContain("Low", text);
        Assert.DoesNotContain("High", text);
    }
}
