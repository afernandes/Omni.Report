using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Documents;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Features.Workspace;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout.Analysis;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class WorkspaceTests : BunitContext
{
    private readonly DesignerState _state = new();
    private readonly BandViewModel _band;

    public WorkspaceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        _band = _state.Report.FindBand(DesignerBandKind.Detail)!;
        for (var i = 0; i < 4; i++)
        {
            _band.AddElement(new ElementViewModel(DesignerElementKind.Label, $"label{i}")
            {
                X = Unit.FromMm(i * 25), Width = Unit.FromMm(20), Height = Unit.FromMm(5), Text = $"Line {i}"
            });
        }
        _state.SelectMany([_band.Elements[1], _band.Elements[2]]);
    }

    private IRenderedComponent<ReportDesigner> Designer() =>
        Render<ReportDesigner>(p => p.Add(d => d.InitialState, _state));

    [Fact]
    public async Task WorkspaceResized_PhoneRotation_PreservesManualZoomAndReport()
    {
        var saved = _state.Save();
        var view = Designer();
        await view.Instance.WorkspaceResized(393, 852, true);
        Assert.Single(view.FindAll(".phone .mobile-nav"));
        await view.Find(".mobile-zoom select").ChangeAsync("125");
        await view.Instance.WorkspaceResized(852, 393, true);
        Assert.Single(view.FindAll(".phone.short-screen"));
        Assert.Equal(1.25, _state.Zoom);
        await view.Instance.WorkspaceResized(1440, 900, false);
        Assert.Empty(view.FindAll(".mobile-nav"));
        Assert.Equal(1.25, _state.Zoom);
        Assert.Equal(saved, await view.InvokeAsync(() => _state.Save()));
    }

    [Fact]
    public async Task CommitTouchZoom_Pinch_DoesNotEditDocument()
    {
        var view = Designer();
        await view.Instance.WorkspaceResized(373, 832, true);
        await view.Instance.CommitTouchZoom(1.5);
        await view.Instance.CommitTouchZoom(double.NaN);
        Assert.Equal(1.5, _state.Zoom);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public async Task Workspace_HostPreferences_RoundTripsGridWithoutChangingDocument()
    {
        var store = new TestPreferencesStore();
        Services.AddSingleton<IDesignerPreferencesStore>(store);
        var saved = _state.Save();
        var view = Render<ReportDesigner>(p => p.Add(d => d.InitialState, _state).Add(d => d.PreferencesKey, "orders"));
        Assert.False(_state.GridVisible);
        await view.Find(".grid-tools button[title='Grid']").ClickAsync(new());
        Assert.True(store.Values["orders"].ShowGrid);
        Assert.Equal(saved, await view.InvokeAsync(() => _state.Save()));
    }

    [Fact]
    public async Task TryCommitGestureAsync_MultipleItemsAndBandGrowth_UndoesTogether()
    {
        var view = Designer();
        var height = _band.Height;
        var first = _band.Elements[1];
        var second = _band.Elements[2];
        var drag = new ReportDesigner.GesturePayload
        {
            Kind = "move", BandKind = "Detail", ElementId = first.Id, XMm = 30, YMm = height.ToMm(),
            Siblings = [new() { Kind = "move", BandKind = "Detail", ElementId = second.Id, XMm = 55 }]
        };
        await view.InvokeAsync(() => second.IsLocked = true);
        Assert.False(await view.InvokeAsync(() => view.Instance.TryCommitGestureAsync(drag)));
        Assert.Equal(Unit.FromMm(25), first.X);
        await view.InvokeAsync(() => second.IsLocked = false);
        Assert.True(await view.InvokeAsync(() => view.Instance.TryCommitGestureAsync(drag)));
        Assert.True(_band.Height > height);
        Assert.Equal(Unit.FromMm(55), second.X);
        Assert.True(await view.InvokeAsync(() => _state.History.Undo()));
        Assert.Equal(height, _band.Height);
        Assert.Equal(Unit.FromMm(25), first.X);
        Assert.Equal(Unit.FromMm(50), second.X);
    }

    [Fact]
    public void Rename_ReferencedItem_PreservesQuotedTextAndUndoesNameAndReferences()
    {
        var item = _band.Elements[0];
        item.Name = "Price";
        var consumer = new ElementViewModel(DesignerElementKind.TextBox, "amount")
        {
            Expression = "ReportItems.Price + ReportItems.PriceTax + 'ReportItems.Price'"
        };
        _band.AddElement(consumer);
        _band.SetExpression("Visible", "ReportItems.Price > 0");
        var rename = RenameComponent.Create(_state.Report, item, "Net");
        Assert.NotNull(rename);
        _state.History.Push(rename);
        Assert.Equal("ReportItems.Net + ReportItems.PriceTax + 'ReportItems.Price'", consumer.Expression);
        Assert.Equal("ReportItems.Net > 0", _band.PropertyExpressions["Visible"]);
        Assert.True(_state.History.Undo());
        Assert.Equal("Price", item.Name);
        Assert.Equal("ReportItems.Price > 0", _band.PropertyExpressions["Visible"]);
    }

    [Fact]
    public void Order_AdjacentItems_KeepsRelativeOrderAndUndoesOnce()
    {
        var original = _band.Elements.ToArray();
        var commands = new SelectionCommands(_state);
        commands.Order(1);
        Assert.Equal([original[0], original[3], original[1], original[2]], _band.Elements.ToArray());
        commands.Order(1);
        Assert.True(_state.History.Undo());
        Assert.False(_state.History.CanUndo);
        Assert.Equal(original, _band.Elements.ToArray());
        commands.Order(-1, true);
        Assert.Equal([original[1], original[2], original[0], original[3]], _band.Elements.ToArray());
    }

    [Fact]
    public void Apply_BoundMemberOrLockedItem_PreservesEntireSelection()
    {
        var first = _band.Elements[1];
        var last = _band.Elements[2];
        last.SetPropertyExpression("Style.BackgroundColor", "'#123456'");
        Assert.False(SelectionEdit.Apply(_state.SelectedElements, _state.History, "Clear",
            e => e.BackgroundColor = Color.White, "Style"));
        Assert.Null(first.BackgroundColor);
        last.IsLocked = true;
        Assert.False(SelectionEdit.Apply(_state.SelectedElements, _state.History, "Bold", e => e.IsBold = true));
        Assert.False(first.IsBold);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public async Task Format_SelectionWithMixedValues_UpdatesAndUndoesAsOneCommand()
    {
        _band.Elements[1].IsBold = true;
        var view = Designer();
        const string bold = ".context-tools button[aria-label='Bold']";
        Assert.Equal("mixed", view.Find(bold).GetAttribute("aria-pressed"));
        view.Find(bold).Click();
        Assert.All(_state.SelectedElements, e => Assert.True(e.IsBold));
        await view.InvokeAsync(() => _state.History.Undo());
        Assert.False(_band.Elements[2].IsBold);
        Assert.True(_band.Elements[1].IsBold);
    }

    [Fact]
    public async Task Analyze_OutsideColumn_RequiresConfirmationAndSupportsUndo()
    {
        var item = _band.Elements[1];
        item.X = Unit.FromMm(205);
        var issues = new ReportAnalyzer().Analyze(_state.BuildDefinition());
        Assert.Contains(issues, issue => issue.Code == "AREA001" && issue.ElementId == item.Id);
        var view = Designer();
        view.Find(".sb-problems").Click();
        var fix = view.Find(".issue button:nth-child(2)");
        fix.Click();
        Assert.Equal(Unit.FromMm(205), item.X);
        view.Find(".issue button:nth-child(2)").Click();
        Assert.True(item.X + item.Width <= _state.Report.PageSetup.ContentWidth);
        await view.InvokeAsync(() => _state.History.Undo());
        Assert.Equal(Unit.FromMm(205), item.X);
    }

    [Fact]
    public async Task Save_StorageFailureThenSuccess_OnlyMarksPersistedChangesClean()
    {
        var storage = new TestReportStorage { Reject = true };
        Services.AddSingleton<IReportStorage>(storage);
        var view = Designer();
        await view.Find(".topbar button[title='Save (Ctrl+S)']").ClickAsync(new());
        Assert.True(_state.IsDirty);
        Assert.Empty(storage.Files);
        Assert.Contains("Rejected", view.Find(".designer-alert").TextContent);
        storage.Reject = false;
        await view.Find(".topbar button[title='Save (Ctrl+S)']").ClickAsync(new());
        Assert.False(_state.IsDirty);
        Assert.Single(storage.Files);
        await view.InvokeAsync(() => _state.CommandPaletteOpen = true);
        await view.Find("[data-command-id='file.library']").ClickAsync(new());
        await view.Find(".dlg-body button").ClickAsync(new());
        Assert.Equal(2, _state.Tabs.Count);
        Assert.Equal(4, _state.Report.FindBand(DesignerBandKind.Detail)!.Elements.Count);
    }

    [Fact]
    public void Transfer_IncompatibleDestination_RejectsBeforeChangingOriginalBand()
    {
        var target = _state.Report.FindBand(DesignerBandKind.PageHeader)!;
        target.Height = Unit.FromMm(2);
        Assert.Null(TransferElementCommand.Create(_state.Report, _band.Elements[0], target, 0));
        Assert.Equal(4, _band.Elements.Count);
        target.Height = Unit.FromMm(8);
        var move = TransferElementCommand.Create(_state.Report, _band.Elements[0], target, 0);
        Assert.NotNull(move);
        _state.History.Push(move);
        Assert.Single(target.Elements);
        Assert.True(_state.History.Undo());
        Assert.Empty(target.Elements);
    }

    [Theory]
    [InlineData("cm", "2.54")]
    [InlineData("in", "1.00")]
    [InlineData("mm", "25.40")]
    public void Display_UnitAndPrecision_ConvertsBothDirections(string unit, string expected)
    {
        var preferences = new WorkspacePreferences { PropertyUnit = unit, Precision = 2 };
        Assert.Equal(expected, preferences.Display(Unit.FromInch(1)));
        Assert.Equal(Unit.FromInch(1), preferences.Length(double.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
