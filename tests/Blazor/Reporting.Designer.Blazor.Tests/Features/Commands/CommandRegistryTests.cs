using Bunit;
using Bunit.Rendering;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// Verifies command routing and availability across menus, the palette and shortcuts.
/// </summary>
public sealed class CommandRegistryTests : BunitContext
{
    public CommandRegistryTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public async Task OnMenuCommand_RegisteredCommands_ReachDesignerActions()
    {
        var state = new DesignerState();
        state.Parameters.Clear();
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        var unrouted = new List<string>();

        foreach (var command in DesignerCommandCatalog.Build([]))
        {
            await RunFromPalette(designer, state, command.Id);
            if (designer.FindAll(".designer-alert").Any(a => a.TextContent.Contains("Unknown command")))
            {
                unrouted.Add(command.Id);
                designer.Find(".designer-alert button").Click();
            }
        }

        unrouted.Should().BeEmpty("a command in the list must do something when chosen");
    }

    [Fact]
    public void CommandPalette_Opened_ListsAllCommandsAndFocusesSearch()
    {
        var commands = DesignerCommandCatalog.Build([]);
        var palette = Render<CommandPalette>(p => p.Add(x => x.Visible, false).Add(x => x.Commands, commands));

        palette.Render(p => p.Add(x => x.Visible, true));

        palette.FindAll(".cmdp-item").Should().HaveCount(commands.Count);
        palette.FindAll(".cmdp-item").Select(i => i.TextContent).Should().Contain(t => t.Contains("Align left"));
        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].Should().NotBeNull("the search box gets focus on open");
    }

    [Fact]
    public void TopBar_WithoutInsertMenu_KeepsEveryToolboxCommandInPalette()
    {
        var commands = DesignerCommandCatalog.Build([]);
        var topBar = Render<TopBar>(p => p.Add(x => x.Commands, commands)
            .AddCascadingValue(new DesignerMenuCoordinator()));
        var palette = Render<CommandPalette>(p => p.Add(x => x.Visible, true).Add(x => x.Commands, commands));

        topBar.FindAll("button").Select(b => b.TextContent.Trim()).Should().NotContain("Insert");
        foreach (var item in ToolboxCatalog.Groups.SelectMany(group => group.Items))
        {
            var id = "insert." + item.Kind.ToString().ToLowerInvariant();
            Assert.Single(palette.FindAll($"[data-command-id='{id}']"));
        }
    }

    [Fact]
    public void TopBar_CompactTrigger_ControlsTheSameSixMenusAndKeyboardFileActions()
    {
        var bar = Render<TopBar>(p => p.Add(x => x.Commands, DesignerCommandCatalog.Build([], hasRdl: true))
            .AddCascadingValue(new DesignerMenuCoordinator()));
        var toggle = bar.Find(".main-menu-toggle");
        toggle.GetAttribute("aria-expanded").Should().Be("false");
        toggle.GetAttribute("aria-controls").Should().Be(bar.Find("nav.menu").Id);
        bar.FindAll(".menu-item").Select(item => item.TextContent.Trim())
            .Should().Equal("File", "Edit", "View", "Arrange", "Report", "Help");
        bar.Find(".menu-item").Click();
        bar.FindAll(".dropdown-panel label[role=button][tabindex='0'] input[type=file]").Should().HaveCount(2);
    }

    [Fact]
    public void TopBar_ArrangeMenu_ExposesAlignmentAndLayerOrder()
    {
        var topBar = Render<TopBar>(p => p.Add(x => x.Commands, DesignerCommandCatalog.Build([]))
            .AddCascadingValue(new DesignerMenuCoordinator()));

        topBar.FindAll("button").First(b => b.TextContent.Trim() == "Arrange").Click();

        var items = topBar.FindAll(".dropdown-item").Select(i => i.TextContent.Trim()).ToList();
        items.Should().Contain(t => t.Contains("Align left")).And.Contain(t => t.Contains("Send to back"));
    }

    [Fact]
    public async Task Validate_UnknownField_ListsAffectedElement()
    {
        var state = new DesignerState();
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        band.Elements.Add(new ElementViewModel(DesignerElementKind.TextBox, "caixa")
        {
            Name = "TotalErrado",
            Expression = "{Fields.CampoQueNaoExiste}",
        });
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));

        await RunFromPalette(designer, state, "report.validate");

        designer.Find(".designer-alert").TextContent.Should().Contain("TotalErrado").And.Contain("Invalid expressions (1)");
    }

    [Fact]
    public async Task Validate_ValidReport_ReportsSuccess()
    {
        var state = new DesignerState();
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));

        await RunFromPalette(designer, state, "report.validate");

        var alert = designer.Find(".designer-alert");
        alert.ClassList.Should().Contain("is-ok");
        alert.TextContent.Should().Contain("No errors found");
    }

    [Fact]
    public void Keyboard_ControlSlash_OpensRegisteredShortcuts()
    {
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, new DesignerState()));

        designer.Find(".report-designer").KeyDown(new KeyboardEventArgs { Key = "/", CtrlKey = true });

        var table = designer.Find(".shortcuts-table").TextContent;
        table.Should().Contain("Ctrl+Z").And.Contain("Undo").And.Contain("Shift+Arrow keys");
    }

    [Fact]
    public void Keyboard_ControlShiftL_TogglesTheme()
    {
        var state = new DesignerState();
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));

        designer.Find(".report-designer").KeyDown(new KeyboardEventArgs { Key = "L", CtrlKey = true, ShiftKey = true });

        state.Theme.Should().Be("dark", "Ctrl+Shift+L is the theme shortcut the menu advertises");
    }

    // By id, not title: titles overlap ("QR Code" contains "Code"). A command still finishing (preview, print) can
    // re-render the palette between finding the item and clicking it, which retires the handler id that was read —
    // so the item is looked up again rather than failing on a stale handler.
    private static async Task RunFromPalette(IRenderedComponent<ReportDesigner> designer, DesignerState state, string id)
    {
        for (var attempt = 1; ; attempt++)
        {
            await designer.InvokeAsync(() => state.CommandPaletteOpen = true);
            try
            {
                await designer.Find($".cmdp-item[data-command-id='{id}']").ClickAsync(new MouseEventArgs());
                return;
            }
            catch (UnknownEventHandlerIdException) when (attempt < 5)
            {
            }
        }
    }
}
