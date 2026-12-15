using Reporting.Designer.Blazor.Features.Documents;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DesignerDocumentManagerTests
{
    private static DesignerDocumentManager Create(DesignerState state, IReportStorage? storage = null,
        Func<Task<bool>>? flush = null, Func<Task>? suspend = null)
    {
        var files = new DocumentFiles(state, storage, (_, _, _, _) => Task.CompletedTask);
        return new(state, files, flush ?? (() => Task.FromResult(true)), suspend ?? (() => Task.CompletedTask));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpenAsync_LateReadAfterTabSwitch_DoesNotReplaceCurrentDocument(bool fail)
    {
        var state = new DesignerState();
        using var manager = Create(state);
        var original = state.ActiveTab;
        var gate = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellation = CancellationToken.None;
        var pending = manager.OpenAsync("old.repx", token =>
        {
            cancellation = token;
            return gate.Task;
        });
        state.OpenNewDocument("Other");
        await manager.ActivateAsync(original);
        Assert.True(cancellation.IsCancellationRequested);
        if (fail) gate.SetException(new IOException("Abandoned read"));
        else gate.SetResult(state.Save());
        Assert.Null(await pending);
        Assert.Same(original, state.ActiveTab);
        Assert.Equal(2, state.Tabs.Count);
    }

    [Fact]
    public async Task OpenAsync_HostResolverThrows_PreservesPreviousTabAndPreview()
    {
        var state = new DesignerState { ResolvePreviewDataSources = _ => throw new IOException("Unavailable") };
        using var manager = Create(state);
        var original = state.ActiveTab;
        state.IsPreviewing = true;
        var bytes = state.SaveRepJson();
        await Assert.ThrowsAsync<IOException>(() => manager.OpenAsync("new.repjson", _ => Task.FromResult(bytes)));
        Assert.Same(original, Assert.Single(state.Tabs));
        Assert.Same(original, state.ActiveTab);
        Assert.True(state.IsPreviewing);
    }

    [Theory]
    [InlineData("switch")]
    [InlineData("replace")]
    [InlineData("edit")]
    public async Task SaveAsync_ChangeDuringWrite_UpdatesOnlyTheSavedRevision(string action)
    {
        var state = new DesignerState();
        using var manager = Create(state);
        var original = state.ActiveTab;
        state.Report.Name = "Orders";
        manager.BeginSaveAs();
        manager.SaveAsName = "Invoice.repjson";
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = manager.SaveAsync(true, bytes =>
        {
            Assert.Equal("Orders", new RepJsonSerializer().LoadFromBytes(bytes).Name);
            return gate.Task;
        }, "Invalid name");
        Assert.True(manager.IsSaving);
        if (action == "switch") state.OpenNewDocument("Other");
        if (action == "replace") state.ReplaceActiveReport(new ReportDefinitionViewModel("Other"));
        if (action == "edit") state.Report.Name = "Updated";
        gate.SetResult();
        await save;

        Assert.False(manager.IsSaving);
        Assert.Equal(action == "edit", original.IsDirty);
        Assert.Equal(action == "replace" ? "Other.omnireport" : "Invoice.repjson", original.FileName);
        if (action != "edit")
        {
            Assert.Equal("Other.omnireport", state.ActiveTab.FileName);
            Assert.Null(state.ActiveTab.StorageName);
        }
    }

    [Fact]
    public async Task CloseAsync_UnconfirmedChanges_LeavesCodeEditorAndTabOpen()
    {
        var state = new DesignerState();
        var suspended = 0;
        using var manager = Create(state, suspend: () =>
        {
            suspended++;
            return Task.CompletedTask;
        });
        var tab = state.OpenNewDocument("Draft");
        tab.Report.Name = "Updated";
        await manager.CloseAsync(tab);
        Assert.Same(tab, manager.Closing);
        manager.CancelDiscard();
        await manager.CloseAsync(tab, discard: true);
        Assert.Same(tab, state.ActiveTab);
        Assert.Equal(0, suspended);

        await manager.CloseAsync(tab);
        await manager.CloseAsync(tab, discard: true);
        Assert.Single(state.Tabs);
        Assert.Equal(1, suspended);
    }

    [Fact]
    public async Task SaveAsync_StoredDocumentReplaced_DoesNotOverwriteExistingFile()
    {
        var state = new DesignerState();
        var storage = new TestReportStorage();
        storage.Files.Add("Orders.omnireport", state.Save());
        using var manager = Create(state, storage);
        await manager.OpenStoredAsync("Orders.omnireport");
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        state.Report.Name = "Other";
        await Assert.ThrowsAsync<IOException>(() => manager.SaveAsync(false, _ => Task.CompletedTask, "Invalid name"));
        Assert.True(state.IsDirty);
        Assert.Null(state.ActiveTab.StorageName);
    }

    [Fact]
    public async Task CreateAsync_WizardCopiesOnlyDeclaredValues_KeepsParentIndependent()
    {
        var state = new DesignerState();
        var original = state.ActiveTab;
        original.PreviewDataRegistry = new();
        original.Parameters.Clear();
        original.Parameters.Add(new DesignerParameter("StartDate", DesignerFieldType.Date, "2026-01-01"));
        original.ParameterValues["StartDate"] = "2026-01-01";
        original.ParameterValues["NotDeclared"] = "private";
        using var manager = Create(state);
        await manager.BeginCreationAsync();
        await manager.CreateAsync(manager.Schema!);

        Assert.Null(manager.Schema);
        Assert.True(state.IsDirty);
        Assert.NotSame(original, state.ActiveTab);
        Assert.Same(original.PreviewDataRegistry, state.PreviewDataRegistry);
        Assert.Equal("2026-01-01", state.ActiveTab.ParameterValues["StartDate"]);
        Assert.DoesNotContain("NotDeclared", state.ActiveTab.ParameterValues.Keys);
        state.ActiveTab.ParameterValues.Clear();
        Assert.Equal(2, original.ParameterValues.Count);
    }

    [Fact]
    public async Task SaveAsync_DisposedDuringDownload_CancelsWithoutNotifyingHostOrRenaming()
    {
        var state = new DesignerState();
        var name = state.ActiveTab.FileName;
        state.Report.Name = "Draft";
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellation = CancellationToken.None;
        var files = new DocumentFiles(state, null, (file, type, _, token) =>
        {
            Assert.Equal("Orders.omnireport", file);
            Assert.Equal("application/zip", type);
            cancellation = token;
            return gate.Task;
        });
        using var manager = new DesignerDocumentManager(state, files, () => Task.FromResult(true), () => Task.CompletedTask);
        manager.BeginSaveAs();
        manager.SaveAsName = "Orders";
        var notifications = 0;
        var save = manager.SaveAsync(true, _ =>
        {
            notifications++;
            return Task.CompletedTask;
        }, "Invalid name");
        manager.Dispose();
        Assert.True(cancellation.IsCancellationRequested);
        gate.SetResult();
        await save;
        Assert.Equal(0, notifications);
        Assert.Equal(name, state.ActiveTab.FileName);
        Assert.True(state.IsDirty);
    }

    [Fact]
    public async Task ActivateAsync_EditorRejectsFlush_PreservesActiveDocument()
    {
        var state = new DesignerState();
        var original = state.ActiveTab;
        var current = state.OpenNewDocument("Other");
        using var manager = Create(state, flush: () => Task.FromResult(false));
        await manager.ActivateAsync(original);
        await manager.CloseAsync(current);
        Assert.Same(current, state.ActiveTab);
        Assert.Equal(2, state.Tabs.Count);
    }

    [Fact]
    public async Task TryOpenAsync_LateChildAfterSwitch_DoesNotActivateChild()
    {
        var state = new DesignerState();
        using var manager = Create(state);
        var owner = new ElementViewModel(DesignerElementKind.Subreport, "child") { SubreportReportId = "Orders" };
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(owner);
        state.SelectedElement = owner;
        var child = Assert.IsType<SubreportElement>(owner.ToElement());
        var gate = new TaskCompletionSource<ReportDefinition?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = manager.Children.TryOpenAsync(child, owner, (_, _) => gate.Task);
        var current = state.OpenNewDocument("Other");
        gate.SetResult(state.BuildDefinition());
        Assert.True(await pending);
        Assert.Same(current, state.ActiveTab);
        Assert.Equal(2, state.Tabs.Count);
    }
}
