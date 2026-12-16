using Reporting.Common;
using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Serialization;
using Reporting.Bands;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TablixStructureTests
{
    private static TablixElement CreateTable() => new()
    {
        HeaderRowCount = 2,
        Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(120), Unit.FromMm(30)),
        ColumnWidths = EquatableArray.Create(1d, 3d, 2d),
        Cells = EquatableArray.Create(
            new TablixCell(0, 0, new LabelElement { Text = "Product" }, RowSpan: 2),
            new TablixCell(0, 1, new LabelElement { Text = "Amount" }, ColumnSpan: 2),
            new TablixCell(1, 1, new LabelElement { Text = "Net" }),
            new TablixCell(1, 2, new LabelElement { Text = "Gross" }),
            new TablixCell(2, 0, new ImageElement { Id = "photo" }),
            new TablixCell(2, 1, new TextBoxElement { Expression = "Fields.Net" }),
            new TablixCell(2, 2, new TextBoxElement { Expression = "Fields.Gross" }))
    };

    [Fact]
    public void Insert_InsideMergedAreas_ExpandsOnlyIntersectingAnchors()
    {
        var table = CreateTable();
        var rows = new FlatTablixEditor(table).InsertRow(1, true);
        Assert.Equal(3, rows.HeaderRowCount);
        Assert.Equal(3, rows.Cells[0].RowSpan);
        Assert.Equal(2, rows.Cells.Count(c => c.RowIndex == 1));
        var both = new FlatTablixEditor(rows).InsertColumn(2);
        Assert.Equal(3, both.Cells[1].ColumnSpan);
        Assert.Equal(3, both.Cells.Count(c => c.ColumnIndex == 2));
        Assert.False(new FlatTablixTemplate(both).HasInvalidSpans);
        Assert.Equal(both.Cells.Count, both.Cells.Select(c => c.Content!.Id).Distinct().Count());
        var restored = new FlatTablixEditor(new FlatTablixEditor(both).RemoveColumn(2)).RemoveRow(1);
        Assert.Equal(table, restored);
    }

    [Fact]
    public void Remove_AnchorOfMerge_PreservesSurvivingContentAndBlocksLastDetailAndColumn()
    {
        var table = CreateTable();
        var rows = new FlatTablixEditor(table).RemoveRow(0);
        Assert.Same(table.Cells[0].Content, rows.Cells[0].Content);
        Assert.Equal(1, rows.Cells[0].RowSpan);
        var columns = new FlatTablixEditor(table).RemoveColumn(1);
        Assert.Same(table.Cells[1].Content, columns.Cells[1].Content);
        Assert.Equal(1, columns.Cells[1].ColumnSpan);
        var single = new FlatTablixEditor(columns).RemoveColumn(0);
        Assert.Throws<InvalidOperationException>(() => new FlatTablixEditor(single).RemoveColumn(0));
        Assert.Throws<InvalidOperationException>(() => new FlatTablixEditor(single).RemoveRow(2));
    }

    [Theory]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public void ChangeAxis_StructureAndResize_RoundTripsWithIndependentUndo(string extension)
    {
        var view = ElementViewModel.FromElement(CreateTable());
        var grid = new TablixSelection(view);
        var history = new CommandHistory();
        grid.Refresh();
        grid.SelectAxis(2, true);
        Assert.False(grid.ChangeAxis(history, true, "remove"));
        Assert.True(grid.ChangeAxis(history, true, "before"));
        Assert.Equal(2, view.Table.DetailRowCount);
        grid.SelectAxis(1, false);
        Assert.True(grid.ChangeAxis(history, false, "after"));
        Assert.Equal(4, grid.Columns);
        var before = view.Table;
        grid.Resize(history, 0, -1);
        Assert.Equal(5, before.Bounds.Width.ToMm() * view.Table.ColumnWidths[0] / view.Table.ColumnWidths.Sum(), 8);
        Assert.Equal(before.ColumnWidths.Sum(), view.Table.ColumnWidths.Sum(), 8);
        Assert.Equal(before.ColumnWidths[2], view.Table.ColumnWidths[2]);
        Assert.Equal(before.Bounds, view.Table.Bounds);
        var resized = view.Table;
        Assert.True(history.Undo());
        Assert.Equal(before, view.Table);
        Assert.True(history.Redo());
        Assert.Equal(resized, view.Table);

        var serializer = ReportFormats.ForFile(extension);
        var definition = new ReportDefinition("Test", PageSetup.A4Portrait,
            DetailBand.Empty with { Elements = EquatableArray.Create<ReportElement>(view.ToElement()) });
        using var stream = new MemoryStream();
        serializer.Save(definition, stream);
        stream.Position = 0;
        var reopened = Assert.IsType<TablixElement>(Assert.Single(serializer.Load(stream).Detail.Elements));
        Assert.Equal(resized.Cells, reopened.Cells);
        Assert.Equal(resized.ColumnWidths, reopened.ColumnWidths);
        Assert.Equal(2, reopened.DetailRowCount);
    }

    [Fact]
    public void DistributeColumns_SelectedRange_PreservesOtherWeights()
    {
        var table = CreateTable();
        var editor = new FlatTablixEditor(table);
        Assert.Equal(new[] { 2d, 2d, 2d }, editor.DistributeColumns(0, 1).ColumnWidths.ToArray());
        Assert.Equal(new[] { 1d, 2.5d, 2.5d }, editor.DistributeColumns(1, 2).ColumnWidths.ToArray());
        Assert.Throws<ArgumentException>(() => editor.WithWidths(1, 2, double.NaN));
        Assert.Throws<ArgumentException>(() => editor.WithWidths(1, 2));
    }

    [Fact]
    public void ResizeRow_InsertAndRemove_TracksHeightsAcrossBlocksAndUndo()
    {
        var view = ElementViewModel.FromElement(CreateTable());
        var grid = new TablixSelection(view);
        var history = new CommandHistory();
        grid.Refresh();
        grid.ResizeRow(history, 2, 12.5);
        grid.ResizeRow(history, 0, 8);
        Assert.True(grid.ChangeAxis(history, true, "header"));
        Assert.Equal(new[] { 8, 6.5, 6.5, 12.5 }, view.Table.RowHeights.ToArray());
        grid.SelectAxis(1, true);
        Assert.True(grid.ChangeAxis(history, true, "remove"));
        Assert.Equal(new[] { 8, 6.5, 12.5 }, view.Table.RowHeights.ToArray());
        Assert.True(history.Undo());
        Assert.Equal(new[] { 8, 6.5, 6.5, 12.5 }, view.Table.RowHeights.ToArray());
        var editor = new FlatTablixEditor(view.Table);
        Assert.Throws<ArgumentException>(() => editor.WithRowHeights(6, 7));
        Assert.Throws<ArgumentException>(() => editor.ResizeRow(1, double.NaN));
        Assert.Throws<ArgumentException>(() => editor.ResizeRow(1, -1));
    }
}
