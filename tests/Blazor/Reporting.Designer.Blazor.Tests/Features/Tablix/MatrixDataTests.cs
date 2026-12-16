using Reporting.CodeFirst;
using Reporting.Common;
using Reporting.DataSources.Enumerable;
using Reporting.Designer.Blazor.Features.Tablix.Data;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class MatrixDataTests
{
    [Theory]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public void Build_CodeFirstMatrix_PreservesLevelsMeasuresAndRelationAfterReopening(string extension)
    {
        var report = ReportBuilder.Create("Sales")
            .DataSource("Stores", new[] { new { Id = 1 } })
            .DataSource("Sales", new[] { new { StoreId = 1, Category = "Books", Month = "Jan", Amount = 4m } })
            .Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")
            .DetailDataSet("Stores")
            .Detail(d => d.Height(10).Tablix(t => t.DataSet("Sales").MasterRelation("StoreSales")
                .RowGroup("Fields.Category", "Fields.Category", descending: true)
                .RowGroup("Fields.Amount").ColumnGroup("Fields.Month")
                .Measure("Revenue", "Fields.Amount", style: s => s with { Format = "C2" })
                .Measure("Orders", "1", TablixAggregation.Count)
                .RowSubtotals().ColumnSubtotals().TotalLabels("Group {0}", "Total")
                .NoRowsMessage("No sales")).At(0, 0).Size(180, 10))
            .Build().Definition;
        var original = Assert.IsType<TablixElement>(Assert.Single(report.Detail.Elements));
        var draft = new MatrixDraft(original, null);
        Assert.Null(draft.Problem([new DesignerRelation("StoreSales", "Stores", "Id", "Sales", "StoreId")]));
        Assert.Equal("Count", draft.Values[1].Aggregation);
        MatrixDraft.Move(draft.Rows, 1, -1);
        MatrixDraft.Move(draft.Values, 0, 1);
        draft.Values[1].Title = "Net";
        var edited = draft.Build();
        var serializer = ReportFormats.ForFile(extension);
        using var stream = new MemoryStream();
        serializer.Save(report with
        {
            Detail = report.Detail with { Elements = EquatableArray.Create<ReportElement>(edited) }
        }, stream);
        stream.Position = 0;
        var saved = Assert.IsType<TablixElement>(Assert.Single(serializer.Load(stream).Detail.Elements));
        Assert.Equal(original.RowGroups[0], saved.RowGroups[1]);
        Assert.Equal(original.ColumnGroups, saved.ColumnGroups);
        Assert.Equal("StoreSales", saved.MasterRelation);
        Assert.Equal("No sales", saved.NoRowsMessage);
        Assert.True(saved.RowSubtotals && saved.ColumnSubtotals);
        Assert.Equal("Group {0}", saved.SubtotalLabel);
        Assert.Equal("Total", saved.GrandTotalLabel);
        Assert.Equal("Net", saved.GetMeasureCells()[1].MeasureTitle);
        Assert.Equal(original.GetMeasureCells()[0].Content, saved.GetMeasureCells()[1].Content);
        Assert.Equal(original.GetMeasureCells()[1].Content, saved.GetMeasureCells()[0].Content);
    }

    [Fact]
    public void Problem_IncompleteOrInvalidDraft_RejectsMissingAxesNestedAggregatesAndUnknownRelations()
    {
        var draft = new MatrixDraft(new TablixElement(), "Sales");
        Assert.True(draft.Converting);
        Assert.NotNull(draft.Problem([]));
        draft.AddGroup(true, "Store");
        draft.AddGroup(false, "Month");
        draft.AddValue("Amount", false);
        Assert.Null(draft.Problem([]));
        draft.Values[0].Operand = "Sum(Fields.Amount)";
        Assert.NotNull(draft.Problem([]));
        draft.Values[0].Operand = "Fields.Amount";
        draft.Relation = "Missing";
        Assert.NotNull(draft.Problem([]));
        draft.Relation = "";
        draft.Rows[0] = draft.Rows[0] with { SortExpression = "(" };
        Assert.NotNull(draft.Problem([]));
    }

    [Fact]
    public async Task ReadAsync_LargeSource_StopsAtBudgetWithoutFetchingAnExtraRecord()
    {
        int reads = 0;
        var source = new EnumerableDataSource<string>("Sales", Enumerable.Range(1, 100)
            .Select(i => { reads++; return i.ToString(); }));
        var sample = new MatrixSampleSource(source, 0, 100);
        Assert.Equal(0, reads);
        await foreach (var _ in sample.ReadAsync()) { }
        Assert.Equal(50, sample.RowsRead);
        Assert.Equal(50, reads);
        var parent = new MatrixSampleSource(source, 2, 1);
        await foreach (var _ in parent.ReadAsync()) { }
        Assert.Equal(1, parent.RowsRead);
        Assert.Equal(53, reads);
    }

    [Fact]
    public async Task ReadAsync_CanceledPreview_StopsReading()
    {
        using var cancellation = new CancellationTokenSource();
        var source = new EnumerableDataSource<string>("Sales", ["a", "b"]);
        var sample = new MatrixSampleSource(source, 0, 50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in sample.ReadAsync(cancellation.Token)) cancellation.Cancel();
        });
        Assert.Equal(1, sample.RowsRead);
    }
}
