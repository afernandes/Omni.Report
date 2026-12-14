using Reporting.Designer.Blazor.Features.Documents;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DocumentTabTests
{
    private static DesignerDocumentManager Create(DesignerState state, IReportStorage? storage = null)
    {
        var files = new DocumentFiles(state, storage, (_, _, _, _) => Task.CompletedTask);
        return new(state, files, () => Task.FromResult(true), () => Task.CompletedTask);
    }

    [Theory]
    [InlineData("Orders.repx")]
    [InlineData("Orders.repjson")]
    public async Task OpenStoredAsync_EditedOriginal_KeepsSavedContentAndIndependentHistory(string name)
    {
        var state = new DesignerState();
        var storage = new TestReportStorage();
        using var manager = Create(state, storage);
        var original = state.ActiveTab;
        var label = new ElementViewModel(DesignerElementKind.Label, "title")
        {
            Text = "Orders",
            Bounds = new(2.Mm(), 1.Mm(), 32.Mm(), 7.Mm())
        };
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(label);
        manager.BeginSaveAs();
        manager.SaveAsName = name;
        await manager.SaveAsync(true, _ => Task.CompletedTask, "Invalid name");
        Assert.False(original.IsDirty);

        state.History.Push(new MoveElementCommand(label, 8.Mm(), 1.Mm()));
        await manager.OpenStoredAsync(name);
        var reopened = state.ActiveTab;
        var copy = Assert.Single(state.Report.FindBand(DesignerBandKind.Detail)!.Elements);
        Assert.NotSame(original, reopened);
        Assert.Equal(name, reopened.FileName);
        Assert.Equal("Orders", copy.Text);
        Assert.Equal(2.Mm(), copy.X);
        Assert.False(reopened.IsDirty);
        Assert.True(original.IsDirty);
        Assert.False(state.History.CanUndo);

        state.History.Push(new MoveElementCommand(copy, 15.Mm(), 1.Mm()));
        await manager.ActivateAsync(original);
        Assert.Equal(8.Mm(), label.X);
        state.History.Undo();
        Assert.Equal(2.Mm(), label.X);
        Assert.Equal(15.Mm(), copy.X);
        await manager.CloseAsync(reopened);
        Assert.Same(reopened, manager.Closing);
        manager.CancelDiscard();
        Assert.Contains(reopened, state.Tabs);
        await manager.ActivateAsync(reopened);
        state.History.Undo();
        Assert.Equal(2.Mm(), copy.X);
        await manager.CloseAsync(reopened);
        Assert.Same(reopened, manager.Closing);
        await manager.CloseAsync(reopened, discard: true);
        Assert.Same(original, Assert.Single(state.Tabs));
        state.History.Redo();
        Assert.Equal(8.Mm(), label.X);
    }

    [Fact]
    public async Task TryOpenAsync_SameNamedChild_ReusesEditsUntilTabIsClosed()
    {
        var state = new DesignerState();
        using var manager = Create(state);
        var parent = state.ActiveTab;
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        var first = new ElementViewModel(DesignerElementKind.Subreport, "first") { SubreportReportId = "Orders" };
        var second = new ElementViewModel(DesignerElementKind.Subreport, "second") { SubreportReportId = "Orders" };
        detail.AddElement(first);
        detail.AddElement(second);
        var definition = new DesignerState().BuildDefinition();
        var reads = 0;

        async Task OpenChildAsync(ElementViewModel owner)
        {
            state.SelectedElement = owner;
            var child = Assert.IsType<SubreportElement>(owner.ToElement());
            Assert.True(await manager.Children.TryOpenAsync(child, owner, (id, _) =>
            {
                Assert.Equal("Orders", id);
                reads++;
                return Task.FromResult<ReportDefinition?>(definition);
            }));
        }

        await OpenChildAsync(first);
        var open = state.ActiveTab;
        Assert.NotSame(parent, open);
        open.Report.Name = "Edited orders";
        await manager.ActivateAsync(parent);
        await OpenChildAsync(second);
        Assert.Same(open, state.ActiveTab);
        Assert.Equal("Edited orders", state.Report.Name);
        Assert.Equal(1, reads);
        await manager.CloseAsync(open);
        Assert.Same(open, manager.Closing);
        await manager.CloseAsync(open, discard: true);
        Assert.Same(parent, state.ActiveTab);
        await OpenChildAsync(first);
        Assert.NotSame(open, state.ActiveTab);
        Assert.Equal(definition.Name, state.Report.Name);
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task TryOpenAsync_SharedInlineDefinition_IsolatesTabsByOwner()
    {
        var state = new DesignerState();
        using var manager = Create(state);
        var parent = state.ActiveTab;
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        var definition = new DesignerState().BuildDefinition();
        var first = ElementViewModel.FromElement(new SubreportElement { Id = "first", InlineDefinition = definition });
        var second = ElementViewModel.FromElement(new SubreportElement { Id = "second", InlineDefinition = definition });
        detail.AddElement(first);
        detail.AddElement(second);

        async Task<DocumentTab> OpenAsync(ElementViewModel owner)
        {
            await manager.ActivateAsync(parent);
            state.SelectedElement = owner;
            var child = Assert.IsType<SubreportElement>(owner.ToElement());
            Assert.True(await manager.Children.TryOpenAsync(child, owner, null));
            Assert.NotSame(parent, state.ActiveTab);
            return state.ActiveTab;
        }

        var firstTab = await OpenAsync(first);
        firstTab.Report.Name = "Local edit";
        var secondTab = await OpenAsync(second);
        Assert.NotSame(firstTab, secondTab);
        Assert.Equal(definition.Name, secondTab.Report.Name);
        Assert.Same(firstTab, await OpenAsync(first));
        Assert.Equal("Local edit", state.Report.Name);
        Assert.Equal(3, state.Tabs.Count);
    }
}
