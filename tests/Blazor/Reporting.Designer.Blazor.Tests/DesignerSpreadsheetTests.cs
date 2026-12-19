using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout.Tabular;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DesignerSpreadsheetTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BuildDefinition_MatrixProjection_PreservesShapeGroupKeyAndMeasures(bool rectangular)
    {
        var report = ReportBuilder.Create("Sales")
            .DataSource("Sales", new[] { new { Store = "A", Month = "Jan", Amount = 4m },
                new { Store = "A", Month = "Jan", Amount = 6m }, new { Store = "B", Month = "Feb", Amount = 7m } })
            .Detail(d => d.Height(8).Tablix(t => t.DataSet("Sales")
                .RowGroup("Fields.Store").ColumnGroup("Fields.Month")
                .Measure("Revenue", "Fields.Amount")
                .Measure("Count", "Fields.Amount", Reporting.Elements.TablixAggregation.Count))
                .Id("sales").At(0, 0).Size(90, 8))
            .MatrixAnalysis("Orders", "sales", rectangular).AnalysisGroupBy(0)
            .Build();
        var designer = new DesignerState();
        designer.LoadDefinition(report.Definition);
        var expected = await report.ProjectAsync((_, _) => true);
        foreach (var bytes in new[] { designer.Save(), designer.SaveRepJson(), designer.SaveOmniJson(), designer.SavePackage() })
        {
            var reopened = new DesignerState();
            reopened.Load(bytes);
            var edited = new Report(reopened.BuildDefinition(), report.DataSources);
            Assert.Equal(report.Definition.Analysis, edited.Definition.Analysis);
            var actual = await edited.ProjectAsync((definition, column) =>
                definition.Analysis == report.Definition.Analysis && report.Definition.Analysis!.Columns.Contains(column));
            Assert.Equal(0, actual.GroupColumn);
            Assert.Equal(expected.Headers, actual.Headers);
            Assert.Equal(expected.Rows.SelectMany(row => row), actual.Rows.SelectMany(row => row));
        }
    }

    [Fact]
    public async Task BuildDefinition_AnalysisProjection_PreservesColumnsAndVisibleRows()
    {
        var report = ReportBuilder.Create("Orders").Language("en-US")
            .DataSource("Orders", new[] { new { Name = "A", Qty = 1 }, new { Name = "B", Qty = 2 } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(8).Band.Visible("Fields.Qty > 1").Label("Row"))
            .Analysis("Sales", "Orders", new AnalysisColumn("Name", "Fields.Name", AnalysisValueType.Text),
                new AnalysisColumn("Quantity", "Fields.Qty", AnalysisValueType.Integer, "N0"))
            .Build();
        var designer = new DesignerState();
        designer.LoadDefinition(report.Definition);
        foreach (var bytes in new[] { designer.Save(), designer.SaveRepJson(), designer.SaveOmniJson(), designer.SavePackage() })
        {
            var reopened = new DesignerState();
            reopened.Load(bytes);
            var edited = new Report(reopened.BuildDefinition(), report.DataSources);
            Assert.Equal(report.Definition.Analysis, edited.Definition.Analysis);
            var actual = await edited.ProjectAsync((definition, column) =>
                definition.Analysis == report.Definition.Analysis && report.Definition.Analysis!.Columns.Contains(column));
            Assert.Equal(new object?[] { "B", 2 }, Assert.Single(actual.Rows));
        }
    }

    [Fact]
    public async Task BuildDefinition_ReopenedReport_PreservesCodeFirstRowRolesAndScalarFormats()
    {
        var report = ReportBuilder.Create("Orders").Language("de-DE")
            .DataSource("Orders", new[] { new { Name = "Total", Price = 12.50m } })
            .DetailDataSet("Orders")
            .ReportHeader(h => h.Height(8).Label("Orders").At(0, 0).Size(50, 6))
            .PageHeader(h => h.Height(8).Label("Amount").At(0, 0).Size(50, 6))
            .Group("Name", "Fields.Name", g => g
                .Header(h => h.Height(8).Text("{Fields.Name}").At(0, 0).Size(50, 6))
                .Detail(d => d.Height(8).Text("{Fields.Price}").Format("C3").At(0, 0).Size(50, 6))
                .Footer(f => f.Height(8).Label("Zwischensumme").At(0, 0).Size(50, 6)))
            .ReportFooter(f => f.Height(8).Label("Summe").At(0, 0).Size(50, 6))
            .Build();
        var designer = new DesignerState();
        designer.LoadDefinition(report.Definition);
        var reopened = new DesignerState();
        reopened.Load(designer.Save());
        var edited = new Report(reopened.BuildDefinition(), report.DataSources);
        var original = LayoutPrimitiveGrid.BuildSemantic(await report.PaginateAsync());
        var actual = LayoutPrimitiveGrid.BuildSemantic(await edited.PaginateAsync());

        RowKind[] roles = [RowKind.Title, RowKind.Header, RowKind.GroupHeader, RowKind.Detail, RowKind.Subtotal, RowKind.Total];
        Assert.Equal(roles, actual.Rows.Select(row => row.Kind));
        Assert.Equal(roles, original.Rows.Select(row => row.Kind));
        foreach (var grid in new[] { original, actual })
        {
            var price = grid.Rows[3].Sources[0];
            Assert.Equal(12.50m, price.SemanticValue);
            Assert.Equal("C3", price.ValueFormat);
            Assert.Equal("de-DE", price.ValueCultureName);
        }
    }
}
