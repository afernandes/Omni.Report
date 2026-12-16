using Reporting.Bands;
using Reporting.Common;
using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout.Analysis;
using Reporting.Paper;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TablixMergeTests
{
    private static TablixElement CreateTable() => new()
    {
        DataSetName = "Orders",
        HeaderRowCount = 1,
        DetailRowCount = 2,
        Cells = EquatableArray.Create(
            new TablixCell(0, 0, new LabelElement { Text = "Order" }),
            new TablixCell(0, 1, new LabelElement { Text = "Customer" }),
            new TablixCell(1, 0, new TextBoxElement { Expression = "Fields.Code" }),
            new TablixCell(1, 1, new TextBoxElement { Expression = "Fields.Name" }),
            new TablixCell(2, 0, new TextBoxElement { Expression = "" }),
            new TablixCell(2, 1, new TextBoxElement { Expression = "" }))
    };

    private static ReportDefinition ReportWith(TablixElement table, string? source = null) =>
        new("Orders", PageSetup.A4Portrait, DetailBand.Empty with
        {
            DataSetName = source,
            Elements = EquatableArray.Create<ReportElement>(table)
        });

    [Fact]
    public void PlanMerge_CrossBlockOrIncompleteRectangle_RejectsSelection()
    {
        var table = CreateTable();
        var editor = new FlatTablixEditor(table);
        var cells = table.Cells;
        Assert.Throws<InvalidOperationException>(() => editor.PlanMerge([cells[0], cells[2]]).Merge(cells[0]));
        Assert.Throws<InvalidOperationException>(() => editor.PlanMerge([cells[2], cells[5]]).Merge());
        Assert.Throws<InvalidOperationException>(() => editor.PlanMerge([cells[2], cells[4] with { }]).Merge());
        var selection = editor.PlanMerge([cells[2], cells[4]]);
        Assert.Throws<ArgumentException>(() => selection.Merge(cells[4]));
        var vertical = selection.Merge();
        Assert.Same(cells[2].Content, vertical.Cells.Single(c => c.RowSpan == 2).Content);
    }

    [Theory]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public void ApplyMerge_ConflictingContent_RequiresCurrentChoiceAndRoundTrips(string extension)
    {
        var view = ElementViewModel.FromElement(CreateTable());
        var grid = new TablixSelection(view);
        var history = new CommandHistory();
        grid.Refresh();
        var before = view.Table;
        grid.Select(grid.Cells[2]);
        grid.Select(grid.Cells[5], extend: true);
        var plan = grid.MergePlan!;
        Assert.Equal(2, plan.Candidates.Count);
        Assert.Throws<InvalidOperationException>(() => plan.Merge());
        Assert.False(grid.ApplyMerge(history, plan));
        grid.Select(grid.Cells[0]);
        Assert.False(grid.ApplyMerge(history, plan, plan.Candidates[1]));
        grid.Select(grid.Cells[2]);
        grid.Select(grid.Cells[5], extend: true);
        Assert.True(grid.ApplyMerge(history, grid.MergePlan!, grid.Cells[3]));
        var merged = view.Table;
        var anchor = Assert.Single(grid.Selected);
        Assert.Equal((1, 0, 2, 2), (anchor.RowIndex, anchor.ColumnIndex, anchor.RowSpan, anchor.ColumnSpan));
        Assert.Equal(before.Cells[3].Content, anchor.Content);

        var serializer = ReportFormats.ForFile(extension);
        using var stream = new MemoryStream();
        serializer.Save(ReportWith(merged), stream);
        stream.Position = 0;
        var reopened = Assert.IsType<TablixElement>(Assert.Single(serializer.Load(stream).Detail.Elements));
        Assert.Equal(merged.Cells, reopened.Cells);
        Assert.Equal("Orders", reopened.DataSetName);

        Assert.True(grid.ApplyMerge(history, grid.MergePlan!));
        Assert.Equal(6, grid.Cells.Select(c => c.Content!.Id).Distinct().Count());
        Assert.Equal(3, grid.Cells.Count(c => c.Content is TextBoxElement { Expression: "" }));
        Assert.True(history.Undo());
        Assert.Equal(merged, view.Table);
        Assert.True(history.Undo());
        Assert.Equal(before, view.Table);
        Assert.True(history.Redo());
        Assert.Equal(merged, view.Table);
    }

    [Theory]
    [InlineData("Orders", "orders", true)]
    [InlineData("Orders", null, true)]
    [InlineData(null, "Orders", false)]
    [InlineData("Customers", "Orders", false)]
    public void Analyze_DetailSource_WarnsAboutAccidentalRepetition(string? detail, string? source, bool expected)
    {
        var report = ReportWith(CreateTable() with { DataSetName = source }, detail);
        var issues = new ReportAnalyzer().Analyze(report);
        Assert.Equal(expected, issues.Any(issue => issue.Code == "TABLE004"));
    }
}
