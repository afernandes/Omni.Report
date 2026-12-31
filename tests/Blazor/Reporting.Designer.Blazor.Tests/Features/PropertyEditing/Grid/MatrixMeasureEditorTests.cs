using Bunit;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class MatrixMeasureEditorTests : BunitContext
{
    [Fact]
    public async Task Edit_ImportedMatrix_UndoesRedoesAndExportsMeasuresInOrder()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var report = ReportBuilder.Create("Sales")
            .DataSource("Sales", new[] { new { Store = "North", Month = "Jan", Quantity = 2, Revenue = 9.99m } })
            .ReportHeader(h => h.Height(10).Tablix(m => m.RowGroup("Fields.Store").ColumnGroup("Fields.Month")
                .Measure("Units", "Fields.Quantity").Measure("Revenue", "Fields.Revenue", style: s => s with { Format = "N2" }))
                .At(0, 0).Size(120, 10)).Detail(d => d.Height(0)).Build();
        var state = new DesignerState { RdlAdapter = new Reporting.Serialization.RdlAdapter() };
        state.LoadRdl(new RdlExporter().SaveToBytes(report.Definition));
        var element = state.Report.Bands.SelectMany(b => b.Elements).Single(e => e.TablixIsMatrix);
        var original = element.MatrixMeasures.ToArray();
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element).AddCascadingValue(state.History));

        grid.FindAll(".matrix-measures fieldset input")[3].Change("Net revenue");
        grid.FindAll("button").Single(b => b.TextContent == "Move up" && !b.HasAttribute("disabled")).Click();
        element.MatrixMeasures.Select(c => c.MeasureTitle).Should().Equal("Net revenue", "Units");
        await grid.InvokeAsync(() => state.History.Undo());
        await grid.InvokeAsync(() => state.History.Undo());
        element.MatrixMeasures.Should().Equal(original);
        await grid.InvokeAsync(() => state.History.Redo());
        await grid.InvokeAsync(() => state.History.Redo());

        grid.FindAll("button").Single(b => b.TextContent == "Add measure").Click();
        grid.FindAll(".matrix-measures fieldset").Should().HaveCount(3);
        grid.FindAll(".matrix-measures fieldset button").Last().Click();
        await grid.InvokeAsync(() => state.History.Undo());
        element.MatrixMeasures.Should().HaveCount(3);
        await grid.InvokeAsync(() => state.History.Redo());

        var reopened = new RdlExporter().LoadFromBytes(state.SaveRdl());
        var saved = reopened.ReportHeader!.Elements.OfType<TablixElement>().Single().GetMeasureCells();
        saved.Select(c => c.MeasureTitle).Should().Equal("Net revenue", "Units");
        saved.Select(c => c.Content!.Id).Should().Equal(original[1].Content!.Id, original[0].Content!.Id);
        var page = (await new Report(reopened, report.DataSources).PaginateAsync()).Pages.Single();
        page.Primitives.OfType<DrawTextPrimitive>().Where(t => t.SemanticValue is decimal)
            .Select(t => t.SemanticValue).Should().Equal(9.99m, 2m);
    }
}
