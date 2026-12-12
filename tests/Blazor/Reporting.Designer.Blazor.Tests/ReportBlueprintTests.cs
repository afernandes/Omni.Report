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
    public async Task Build_EachTemplate_ReopensInBothFormatsAndProducesPdf(ReportTemplate template)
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
        foreach (var json in new[] { false, true })
        {
            var reopened = new DesignerState();
            if (json) reopened.LoadRepJson(state.SaveRepJson());
            else reopened.Load(state.Save());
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
}
