using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Common;
using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TablixSurfaceTests : BunitContext
{
    [Fact]
    public async Task Edit_MergedCell_CancelLeavesHistoryCleanAndEnterUpdatesOnlyTheAnchor()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var table = new TablixElement
        {
            Cells = EquatableArray.Create(
                new TablixCell(0, 0, new LabelElement { Text = "Sales" }, ColumnSpan: 2),
                new TablixCell(1, 0, new TextBoxElement { Expression = "Fields.Net" }),
                new TablixCell(1, 1, new TextBoxElement { Expression = "Fields.Tax" }))
        };
        var view = ElementViewModel.FromElement(table);
        var grid = new TablixSelection(view);
        grid.Refresh();
        var history = new CommandHistory();
        var cut = Render<TablixSurface>(p => p.Add(c => c.Expanded, true)
            .AddCascadingValue(grid).AddCascadingValue(history));
        await cut.Find("[role=grid]").FocusAsync(new FocusEventArgs());
        Assert.Equal("A1:B1", grid.Address);
        Assert.Equal("2", cut.Find("[aria-selected=true]").GetAttribute("aria-colspan"));
        await cut.Find("[role=grid]").KeyDownAsync(new KeyboardEventArgs { Key = "F2" });
        await cut.Find(".cell input").InputAsync(new() { Value = "Discard" });
        await cut.Find(".cell input").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        Assert.False(history.CanUndo);
        Assert.Same(table, view.Table);

        await cut.Find("[role=grid]").KeyDownAsync(new KeyboardEventArgs { Key = "F2" });
        await cut.Find(".cell input").InputAsync(new() { Value = "Revenue" });
        await cut.Find(".cell input").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("Revenue", Assert.IsType<LabelElement>(view.Table.Cells[0].Content).Text);
        Assert.Same(table.Cells[1], view.Table.Cells[1]);
        Assert.Equal(2, view.Table.Cells[0].ColumnSpan);
        Assert.True(history.Undo());
        Assert.Equal(table.Cells, view.Table.Cells);
        Assert.True(history.Redo());
        Assert.Equal("Revenue", Assert.IsType<LabelElement>(view.Table.Cells[0].Content).Text);
    }

    [Fact]
    public void Render_CellAppearance_UsesSharedEdgesAndSanitizesFontFamily()
    {
        var red = new BorderSide(BorderLineStyle.Solid, Unit.FromPoint(2), Color.Red);
        var first = new LabelElement { Text = "First", Style = new Style(Border: Border.None with { Right = red }) };
        var second = new LabelElement
        {
            Text = "Second",
            Style = new Style(Font: new Font("Unsafe';color:red", 10), Border: Border.None,
                BackgroundColor: Color.Blue, HorizontalAlignment: HorizontalAlignment.Right)
        };
        var grid = new TablixSelection(ElementViewModel.FromElement(new TablixElement
        {
            Cells = EquatableArray.Create(new TablixCell(0, 0, first), new TablixCell(0, 1, second))
        }));
        grid.Refresh();
        var cut = Render<TablixSurface>(p => p.Add(c => c.Expanded, true).AddCascadingValue(grid));
        var cells = cut.FindAll("[role=gridcell]");
        Assert.Contains("solid #FF0000FF", cells[0].GetAttribute("style"));
        string? css = cells[1].GetAttribute("style");
        Assert.Contains("border-left:none", css);
        Assert.Contains("background:#0000FFFF", css);
        Assert.Contains("text-align:right", css);
        Assert.DoesNotContain("Unsafe", css);
    }
}
