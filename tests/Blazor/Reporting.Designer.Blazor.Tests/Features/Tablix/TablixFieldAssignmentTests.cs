using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TablixFieldAssignmentTests
{
    private static TablixSelection CreateGrid(TablixElement table)
    {
        var state = new DesignerState();
        state.DataSources.Clear();
        state.DataSources.Add(new DesignerDataSource("Sales",
        [
            new DesignerField("Store", DesignerFieldType.Text),
            new DesignerField("Revenue", DesignerFieldType.Money),
            new DesignerField("Units", DesignerFieldType.Number)
        ]));
        var grid = new TablixSelection(ElementViewModel.FromElement(table)) { Designer = state };
        grid.Refresh();
        return grid;
    }

    [Fact]
    public void Assign_DefaultSource_UsesHeaderCaptionDetailTemplateAndRawExpression()
    {
        var grid = CreateGrid(new TablixElement
        {
            Cells = new([
                new TablixCell(0, 0, new LabelElement { Text = "Header" }, ColumnSpan: 2),
                new TablixCell(1, 0, new LabelElement { Text = "Value" }),
                new TablixCell(1, 1, new TextBoxElement { Expression = "1" })
            ])
        });
        var history = new CommandHistory();
        var columns = grid.Owner.TablixColumns;
        var (header, expression, width) = columns[0];
        Assert.Equal("Header", header);
        Assert.Equal("", expression);
        Assert.Equal(0d, width);
        Assert.True(columns[0].CanEditHeader);
        Assert.False(columns[0].CanEditExpression);
        Assert.False(columns[1].CanEditHeader);
        Assert.True(columns[1].CanEditExpression);
        Assert.Equal("Sales", grid.SourceName);
        grid.Assign(history, "A1:B1", "Store");
        grid.Assign(history, "A2", "Store");
        grid.Assign(history, "B2", "Revenue");
        Assert.Equal("Store", Assert.IsType<LabelElement>(grid.Cells[0].Content).Text);
        Assert.Equal("{Fields.Store}", Assert.IsType<LabelElement>(grid.Cells[1].Content).Text);
        Assert.Equal("Fields.Revenue", Assert.IsType<TextBoxElement>(grid.Cells[2].Content).Expression);
        Assert.Equal("B2", grid.Address);
        Assert.True(history.Undo());
        grid.Refresh();
        Assert.Equal("1", Assert.IsType<TextBoxElement>(grid.Cells[2].Content).Expression);
        Assert.Equal("Store", Assert.IsType<LabelElement>(grid.Cells[0].Content).Text);
    }

    [Fact]
    public void Assign_UnknownFieldInvalidTargetOrLockedTable_DoesNotCreateHistory()
    {
        var grid = CreateGrid(new TablixElement
        {
            DataSetName = "Sales",
            Cells = new([new TablixCell(1, 0, new ImageElement())])
        });
        var history = new CommandHistory();
        grid.Assign(history, "A2", "Missing");
        grid.Assign(history, "B2", "Revenue");
        grid.Assign(history, "A2", "Store");
        grid.Owner.IsLocked = true;
        grid.Assign(history, "A2", "Revenue");
        Assert.False(history.CanUndo);
        Assert.IsType<ImageElement>(Assert.Single(grid.Cells).Content);
    }

    [Fact]
    public void Assign_MatrixAxesAndMeasures_PreservesExistingGroupsAndInfersAggregation()
    {
        var grid = CreateGrid(new TablixElement
        {
            DataSetName = "Sales",
            RowGroups = new([new TablixGroup("Rows0", "Fields.Store")]),
            ColumnGroups = new([new TablixGroup("Cols0", "Fields.Units")]),
            Cells = new([
                new TablixCell(0, 0, new LabelElement { Text = "Sales" }),
                new TablixCell(1, 1, new TextBoxElement { Expression = "Count(1)" })
            ])
        });
        var history = new CommandHistory();
        grid.Assign(history, "A1", "Revenue");
        Assert.False(history.CanUndo);
        grid.Assign(history, "row", "Units");
        grid.Assign(history, "column", "Store");
        grid.Assign(history, "value", "Revenue");
        grid.Assign(history, "value", "Store");
        grid.Assign(history, "B2", "Units");
        var table = grid.Owner.Table;
        Assert.Equal(["Fields.Store", "Fields.Units"], table.RowGroups.Select(g => g.GroupExpression));
        Assert.Equal(["Fields.Units", "Fields.Store"], table.ColumnGroups.Select(g => g.GroupExpression));
        Assert.Equal(["Sum(Fields.Units)", "Sum(Fields.Revenue)", "Count(Fields.Store)"],
            table.GetMeasureCells().Select(c => Assert.IsType<TextBoxElement>(c.Content).Expression));
        Assert.True(history.Undo());
        Assert.Equal("Count(1)", Assert.IsType<TextBoxElement>(grid.Owner.Table.GetMeasureCells()[0].Content).Expression);
    }
}
