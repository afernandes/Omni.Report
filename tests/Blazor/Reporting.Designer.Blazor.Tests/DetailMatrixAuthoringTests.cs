using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DetailMatrixAuthoringTests : BunitContext
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Preview_MatrixInDetail_UsesBandAndMatrixBindingsIndependently(bool useJson)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var data = ReportBuilder.Create("Sales")
            .DataSource("Stores", new[] { new { Id = 1 }, new { Id = 2 } })
            .DataSource("Sales", new[]
            {
                new { Store = "Central", Month = "Jan", Amount = 11.25m },
                new { Store = "Central", Month = "Jan", Amount = 8.75m },
                new { Store = "North", Month = "Jan", Amount = 31.50m }
            }).Build();
        var state = new DesignerState();
        state.DataSources.Clear();
        foreach (var source in data.Definition.DataSources)
        {
            state.DataSources.Add(DesignerDataSource.FromDefinition(source));
        }

        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        var table = new ElementViewModel(DesignerElementKind.Tablix, "sales-matrix")
        {
            Width = Unit.FromMm(120),
            Height = Unit.FromMm(10)
        };
        detail.AddElement(table);
        var grid = Render<PropertyGrid>(p => p.Add(c => c.Element, table).AddCascadingValue(state.History));
        grid.Find("[aria-label='Table dataset']").Change("Sales");
        grid.Find("[aria-label='Matrix mode']").Change(true);
        grid.Find("[aria-label='Row groups']").Change("Fields.Store");
        grid.Find("[aria-label='Column groups']").Change("Fields.Month");
        grid.Find("input[placeholder='Sum(Fields.Amount)']").Change("Sum(Fields.Amount)");

        var dialog = Render<BandPropertiesDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.Band, detail).Add(c => c.DataSetNames, state.DataSources.Select(s => s.Name)));
        var binding = dialog.Find("input[list]");
        Assert.Equal(new[] { "Stores", "Sales" }, dialog.FindAll("datalist option").Select(o => o.GetAttribute("value")));
        await Verify(null, 1);
        binding.Change("Stores");
        await Verify("Stores", 2);
        binding.Change("");
        await Verify(null, 1);

        async Task Verify(string? expectedBinding, int occurrences)
        {
            IReportSerializer serializer = useJson ? new RepJsonSerializer() : new RepxSerializer();
            var reopened = new DesignerState();
            reopened.LoadDefinition(serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition())));
            var definition = reopened.BuildDefinition();
            Assert.Equal(expectedBinding, definition.Detail.DataSetName);
            var pages = await new Report(definition, data.DataSources).PaginateAsync();
            var values = pages.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>()
                .Select(t => t.SemanticValue).OfType<decimal>().ToArray();
            Assert.Equal(occurrences, values.Count(v => v == 20m));
            Assert.Equal(occurrences, values.Count(v => v == 31.50m));
        }
    }
}
