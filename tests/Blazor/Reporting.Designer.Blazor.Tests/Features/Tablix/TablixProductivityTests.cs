using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Designer.Blazor.Features.Tablix;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TablixProductivityTests : BunitContext
{
    private static TablixSelection CreateSelection()
    {
        var table = new TablixElement
        {
            DataSetName = "Orders",
            Cells = new([
                new TablixCell(0, 0, new LabelElement { Text = "Order" }, ColumnSpan: 2),
                new TablixCell(1, 0, new TextBoxElement { Expression = "Fields.Code" }),
                new TablixCell(1, 1, new TextBoxElement { Expression = "Fields.Amount" })
            ])
        };
        var grid = new TablixSelection(ElementViewModel.FromElement(table));
        grid.Refresh();
        return grid;
    }

    [Fact]
    public async Task KeyDown_CopyPasteAndUndo_RestoresOriginalContentAndIdentity()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var grid = CreateSelection();
        var history = new CommandHistory();
        var original = grid.Cells[2];
        grid.Select(grid.Cells[1]);
        var surface = Render<TablixSurface>(p => p.Add(c => c.Expanded, true)
            .AddCascadingValue(grid).AddCascadingValue(history));
        var cells = surface.Find("[role=grid]");
        await cells.KeyDownAsync(new KeyboardEventArgs { CtrlKey = true, Key = "c" });
        await cells.KeyDownAsync(new KeyboardEventArgs { Key = "End" });
        await cells.KeyDownAsync(new KeyboardEventArgs { CtrlKey = true, Key = "v" });
        Assert.Equal("Fields.Code", Assert.IsType<TextBoxElement>(grid.Cells[2].Content).Expression);
        Assert.NotEqual(grid.Cells[1].Content!.Id, grid.Cells[2].Content!.Id);
        await cells.KeyDownAsync(new KeyboardEventArgs { CtrlKey = true, Key = "z" });
        Assert.Equal(original, grid.Cells[2]);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void Paste_PartialMergeOrLockedOwner_LeavesHistoryUntouched()
    {
        var grid = CreateSelection();
        var history = new CommandHistory();
        grid.Select(grid.Cells[1]);
        grid.Copy();
        grid.Select(grid.Cells[0]);
        Assert.False(grid.CanPaste);
        grid.Paste(history);
        grid.Select(grid.Cells[2]);
        Assert.True(grid.CanPaste);
        grid.Owner.IsLocked = true;
        grid.Paste(history);
        Assert.False(history.CanUndo);
        Assert.Equal(3, grid.Cells.Count);
    }

    [Fact]
    public void Copy_DisconnectedSelection_DisablesCopyAndPreservesLastDetail()
    {
        var grid = CreateSelection();
        grid.Select(grid.Cells[0]);
        grid.Select(grid.Cells[2], toggle: true);
        Assert.False(grid.CanCopy);
        grid.Select(grid.Cells[1]);
        Assert.False(grid.CanRemove(true));
        Assert.False(grid.ChangeAxis(new CommandHistory(), true, "remove"));
    }
}
