using Reporting.Bands;
using Reporting.Common;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Paper;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TablixIntegrityTests
{
    private static TablixElement CreateTable() => new()
    {
        Cells = EquatableArray.Create(
            new TablixCell(0, 0, new LabelElement { Id = "head", Text = "Sales", Style = new Style(BackgroundColor: Color.Blue) }, ColumnSpan: 2),
            new TablixCell(1, 0, new TextBoxElement { Id = "amount", Expression = "Fields.Amount", Style = new Style(Format: "C2") }),
            new TablixCell(1, 1, new TextBoxElement { Id = "units", Expression = "Fields.Units" }))
    };

    [Theory]
    [InlineData("width")]
    [InlineData("header")]
    [InlineData("expression")]
    [InlineData("append")]
    public void EditColumns_MergedHeader_PreservesUnrelatedContent(string operation)
    {
        var table = CreateTable();
        var view = ElementViewModel.FromElement(table);
        var expected = table.Cells.ToArray();
        switch (operation)
        {
            case "width":
                view.SetTablixColumn(0, width: 2);
                Assert.Equal(2, view.Table.ColumnWidths[0]);
                break;
            case "header":
                view.SetTablixColumn(0, header: "Total");
                expected[0] = expected[0] with { Content = ((LabelElement)expected[0].Content!) with { Text = "Total" } };
                break;
            case "expression":
                view.SetTablixColumn(0, expression: "Fields.Total");
                expected[1] = expected[1] with { Content = ((TextBoxElement)expected[1].Content!) with { Expression = "Fields.Total" } };
                break;
            case "append":
                view.AddTablixColumn();
                Assert.Equal(2, view.Table.Cells.Last().ColumnIndex);
                Assert.Equal(5, view.Table.Cells.Select(c => c.Content!.Id).Distinct().Count());
                break;
        }
        Assert.Equal(expected, view.Table.Cells.Take(3));
        Assert.False(new FlatTablixTemplate(view.Table).HasInvalidSpans);
    }

    [Fact]
    public void RemoveColumn_CoveredHeaderAndImage_ShrinksSpanAndMovesContent()
    {
        var table = CreateTable();
        var image = new ImageElement { Id = "image" };
        var view = ElementViewModel.FromElement(table with
        {
            Cells = new(table.Cells.Take(2).Append(new TablixCell(1, 1, image))),
            ColumnWidths = EquatableArray.Create(2d, 3d)
        });
        Assert.False(view.TablixColumns[1].CanEditHeader);
        Assert.False(view.TablixColumns[1].CanEditExpression);
        var before = view.Table;
        view.SetTablixColumn(1, "Ignored", "Ignored");
        view.SetTablixColumn(-1, width: 42);
        view.SetTablixColumn(1, width: double.NaN);
        Assert.Same(before, view.Table);
        view.RemoveTablixColumn(0);
        Assert.Equal(1, view.Table.Cells[0].ColumnSpan);
        Assert.Equal(new TablixCell(1, 0, image), view.Table.Cells[1]);
        Assert.Equal(3, Assert.Single(view.Table.ColumnWidths));
    }

    [Theory]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public void EditCells_MultiSelection_RoundTripsAsOneUndoableCommand(string extension)
    {
        var view = ElementViewModel.FromElement(CreateTable());
        var before = view.Table;
        var history = new CommandHistory();
        var grid = new TablixSelection(view);
        grid.Refresh();
        grid.SelectAxis(1, true);
        Assert.Equal("A2:B2", grid.Address);
        Assert.True(SelectionEdit.Apply(grid.Targets, history, "Format cells", item => item.BackgroundColor = Color.Blue));
        var after = view.Table;
        Assert.All(after.Cells.Skip(1), cell => Assert.Equal(Color.Blue, cell.Content!.Style.BackgroundColor));
        Assert.Equal("C2", after.Cells[1].Content!.Style.Format);
        grid.Clear();
        Assert.True(history.Undo());
        Assert.Equal(before, view.Table);
        Assert.False(history.CanUndo);
        Assert.True(history.Redo());
        Assert.Equal(after, view.Table);
        var definition = new ReportDefinition("Sales", PageSetup.A4Portrait,
            DetailBand.Empty with { Elements = EquatableArray.Create<ReportElement>(view.ToElement()) });
        var serializer = ReportFormats.ForFile(extension);
        using var stream = new MemoryStream();
        serializer.Save(definition, stream);
        stream.Position = 0;
        var restored = Assert.IsType<TablixElement>(Assert.Single(serializer.Load(stream).Detail.Elements));
        Assert.Equal(after.Cells, restored.Cells);
    }

    [Fact]
    public void Select_AdjacentMergedCells_ExpandsRangeWithoutChangingReport()
    {
        var view = ElementViewModel.FromElement(CreateTable());
        int changes = 0;
        view.Changed += () => changes++;
        var grid = new TablixSelection(view);
        grid.Refresh();
        grid.Select(grid.Cells[0]);
        Assert.Equal("A1:B1", grid.Address);
        grid.Move("ArrowDown", true);
        Assert.Equal("A1:B2", grid.Address);
        Assert.Equal(3, grid.Targets.Count);
        grid.Select(grid.Cells[1], toggle: true);
        Assert.Equal(2, grid.Targets.Count);
        grid.SelectAxis(1, false);
        Assert.Equal(3, grid.Targets.Count);
        grid.Clear();
        Assert.Equal(0, changes);
    }

    [Fact]
    public void SelectAxis_MultiRowHeader_ResolvesVerticalSpansAndSparseColumns()
    {
        var table = new TablixElement
        {
            HeaderRowCount = 2,
            Cells = EquatableArray.Create(
                new TablixCell(0, 0, new LabelElement { Text = "Product" }, RowSpan: 2),
                new TablixCell(0, 1, new LabelElement { Text = "Sales" }, ColumnSpan: 2),
                new TablixCell(1, 1, new LabelElement { Text = "Net" }),
                new TablixCell(1, 2, new LabelElement { Text = "Gross" }),
                new TablixCell(2, 26, new TextBoxElement { Expression = "Fields.Total" }))
        };
        var view = ElementViewModel.FromElement(table);
        var grid = new TablixSelection(view);
        grid.Refresh();
        grid.SelectAxis(1, true);
        Assert.Equal("A1:AA2", grid.Address);
        Assert.Equal(4, grid.Targets.Count);
        grid.Select(grid.Cells[0]);
        grid.Move("ArrowRight", false);
        Assert.Equal("B1:C1", grid.Address);
        grid.ReplaceText(new CommandHistory(), "Revenue");
        Assert.Equal("Revenue", Assert.IsType<LabelElement>(view.Table.Cells[1].Content).Text);
        Assert.Equal(2, view.Table.Cells[1].ColumnSpan);
        Assert.Same(table.Cells[0], view.Table.Cells[0]);
    }

    [Fact]
    public void EditColumns_InvalidOrExtremeDefinition_DoesNotAllocateSlotsOrDiscardCells()
    {
        foreach (int span in new[] { 0, int.MaxValue - 1, int.MaxValue })
        {
            var table = new TablixElement { Cells = EquatableArray.Create(new TablixCell(0, 0, new LabelElement { Text = "Title" }, span)) };
            var view = ElementViewModel.FromElement(table);
            var grid = new TablixSelection(view);
            grid.Refresh();
            Assert.True(grid.Invalid);
            Assert.Empty(grid.Cells);
            view.AddTablixColumn();
            Assert.Same(table, view.Table);
        }
    }

    [Fact]
    public void ReplaceText_MatrixMeasure_PreservesTitleFormatAndOtherTemplates()
    {
        var table = new TablixElement
        {
            RowGroups = EquatableArray.Create(new TablixGroup("Store", "Fields.Store")),
            ColumnGroups = EquatableArray.Create(new TablixGroup("Month", "Fields.Month")),
            Cells = EquatableArray.Create(
                new TablixCell(1, 1, new TextBoxElement { Expression = "Sum(Fields.Units)" }),
                new TablixCell(1, 2, new TextBoxElement { Expression = "Sum(Fields.Price)", Style = new Style(Format: "C2") })
                { MeasureTitle = "Revenue" })
        };
        var view = ElementViewModel.FromElement(table);
        var grid = new TablixSelection(view);
        grid.Refresh();
        grid.Select(grid.Cells[1]);
        grid.ReplaceText(new CommandHistory(), "Sum(Fields.Total)");
        Assert.Equal("Revenue", view.MatrixMeasures[1].MeasureTitle);
        Assert.Equal("Sum(Fields.Total)", Assert.IsType<TextBoxElement>(view.MatrixMeasures[1].Content).Expression);
        Assert.Equal("C2", view.MatrixMeasures[1].Content!.Style.Format);
        Assert.Same(table.Cells[0], view.Table.Cells[0]);
        Assert.Equal(table.ColumnGroups, view.Table.ColumnGroups);
    }

    [Fact]
    public void ResolveWeights_PartialColumnWidths_UsesPaginationFallbackWithoutChangingTheDefinition()
    {
        var widths = EquatableArray.Create(2d, 4d);
        Assert.Equal(new[] { 2d, 4d, 2d }, FlatTablixTemplate.ResolveWeights(widths, 3));
        Assert.Equal(new[] { 1d, 1d }, FlatTablixTemplate.ResolveWeights(default, 2));
        Assert.Equal(2, widths.Count);
    }
}
