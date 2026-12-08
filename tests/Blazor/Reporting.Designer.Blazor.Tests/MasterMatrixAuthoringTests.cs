using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class MasterMatrixAuthoringTests : BunitContext
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edit_MasterRelation_RoundTripsAndCanBeCleared(bool useJson)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var report = ReportBuilder.Create("Store sales")
            .DataSource("Stores", new[] { new { Id = 1 }, new { Id = 2 } })
            .DataSource("Sales", new[] { new { StoreId = 1, Amount = 7m }, new { StoreId = 2, Amount = 5m } })
            .DataSource("Returns", Array.Empty<int>())
            .DetailDataSet("Stores")
            .Detail(d => d.Tablix(t => t.DataSet("Sales").RowGroup("'Books'").ColumnGroup("'Jan'")
                .Measure("Revenue", "Fields.Amount")).At(0, 0).Size(120, 10))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        state.Relations.Add(new DesignerRelation("StoreSales", "Stores", "Id", "Sales", "StoreId"));
        state.Relations.Add(new DesignerRelation("StoreReturns", "Stores", "Id", "Returns", "StoreId"));
        var element = Assert.Single(state.Report.FindBand(DesignerBandKind.Detail)!.Elements);
        var panel = Render<RightPanel>(p => p.Add(c => c.Report, state.Report)
            .Add(c => c.Selected, element).Add(c => c.Relations, state.Relations).AddCascadingValue(state.History));
        var select = panel.Find("[aria-label='Master relation']");
        Assert.Equal(new[] { "", "StoreSales" }, select.QuerySelectorAll("option").Select(o => o.GetAttribute("value")));

        select.Change("StoreSales");
        await Verify("StoreSales", [7m, 5m]);
        select.Change("");
        await Verify(null, [12m, 12m]);

        async Task Verify(string? expectedRelation, decimal[] expectedValues)
        {
            IReportSerializer serializer = useJson ? new RepJsonSerializer() : new RepxSerializer();
            var reopened = new DesignerState();
            reopened.LoadDefinition(serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition())));
            var definition = reopened.BuildDefinition();
            var matrix = Assert.IsType<TablixElement>(Assert.Single(definition.Detail.Elements));
            Assert.Equal(expectedRelation, matrix.MasterRelation);
            var result = await new Report(definition, report.DataSources).PaginateAsync();
            var values = result.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>()
                .Select(t => t.SemanticValue).OfType<decimal>();
            Assert.Equal(expectedValues, values);
        }
    }
}
