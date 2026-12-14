using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DesignerCommandRoutingTests : BunitContext
{
    public DesignerCommandRoutingTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void CreateService_MissingCommandBinding_ReportsCommandId()
    {
        var command = new DesignerCommand("edit.missing", "Missing", "Edit", "copy");
        var error = Assert.Throws<InvalidOperationException>(() => new DesignerCommandService(
            new DesignerState(), [command], [], key => key, new(), () => false, _ => { }));

        error.Message.Should().Contain(command.Id);
    }

    [Fact]
    public async Task ExecuteAsync_ExportStartedAfterRendering_RechecksAvailability()
    {
        var busy = false;
        var calls = 0;
        var bindings = new DesignerCommandBindings();
        bindings.Bind("file.print", () => calls++);
        var service = new DesignerCommandService(new DesignerState(),
            [new("file.print", "Print", "File", "printer")], [], key => key, bindings, () => busy, _ => { });

        service.CanExecute("file.print").Should().BeTrue();
        busy = true;
        service.Commands.Single().DisabledReason!().Should().NotBeNull();
        await service.ExecuteAsync("file.print");
        calls.Should().Be(0);
        busy = false;
        await service.ExecuteAsync("file.print");
        calls.Should().Be(1);
    }

    [Fact]
    public async Task Paste_BandContextMenuAndKeyboardUndo_UseSameHistory()
    {
        var state = new DesignerState();
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        state.Clipboard = [new ElementViewModel(DesignerElementKind.Label, "original")];
        var initial = band.Elements.Count;

        await designer.InvokeAsync(() => designer.Instance.OpenBandContextMenu(band, 30, 40));
        designer.FindAll(".ctx-item").Single(item => item.TextContent.Contains("Paste here")).Click();
        band.Elements.Should().HaveCount(initial + 1);
        designer.Find(".report-designer").KeyDown(new KeyboardEventArgs { Key = "z", CtrlKey = true });
        band.Elements.Should().HaveCount(initial);
        designer.Find(".tb-btn[title='Redo (Ctrl+Y)']").Click();
        band.Elements.Should().HaveCount(initial + 1);
    }

    [Fact]
    public async Task Align_BoundPosition_DisablesToolbarAndContextMenuButAllowsCopy()
    {
        var state = new DesignerState();
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var first = new ElementViewModel(DesignerElementKind.Label, "first");
        var second = new ElementViewModel(DesignerElementKind.Label, "second");
        band.Elements.Add(first);
        band.Elements.Add(second);
        first.SetPropertyExpression("Bounds.X", "Fields.Left");
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        await designer.InvokeAsync(() =>
        {
            state.SelectMany([first, second]);
            designer.Instance.OpenElementContextMenu(first, 30, 40);
        });

        designer.Find(".tb-btn[title='Align left']").HasAttribute("disabled").Should().BeTrue();
        designer.FindAll(".ctx-item").Single(item => item.TextContent.Contains("Align left"))
            .HasAttribute("disabled").Should().BeTrue();
        designer.Find(".tb-btn[title='Copy (Ctrl+C)']").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public async Task ToggleGrid_PageContextMenuAndToolbar_PersistBothChanges()
    {
        var state = new DesignerState();
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        var initial = state.GridVisible;
        var writes = JSInterop.Invocations.Count(i => i.Identifier == "omniDesigner.writePreferences");
        await designer.InvokeAsync(() => designer.Instance.OpenPageContextMenu(30, 40));
        designer.FindAll(".ctx-item").Single(item => item.TextContent.Contains("grid")).Click();
        state.GridVisible.Should().Be(!initial);
        designer.Find(".tb-btn[title='Grid']").Click();
        state.GridVisible.Should().Be(initial);
        JSInterop.Invocations.Count(i => i.Identifier == "omniDesigner.writePreferences").Should().Be(writes + 2);
    }
}
