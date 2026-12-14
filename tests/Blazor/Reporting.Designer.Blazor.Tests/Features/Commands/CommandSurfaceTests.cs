using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Omni.Localization;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Localization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class CommandSurfaceTests : BunitContext
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    public void Execute_LocalizedMenuAndPalette_UseTheSameCommandId(string cultureName)
    {
        using var culture = new TestCulture(cultureName);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddOmniReportLocalization();
        var localizer = Services.GetRequiredService<IOmniLocalizer<ReportResource>>();
        var commands = DesignerCommandCatalog.Build([], key => localizer[key])
            .Where(command => command.Id is "file.save" or "file.saveas")
            .ToArray();
        var selected = commands.Single(command => command.Id == "file.saveas");
        var executed = new List<string>();
        var menu = Render<MenuCommandItem>(p => p
            .Add(c => c.Command, selected)
            .Add(c => c.OnSelect, executed.Add));
        Assert.Contains(localizer["Save as…"], menu.Find("button").TextContent);
        menu.Find("button").Click();

        var palette = Render<CommandPalette>(p => p
            .Add(c => c.Commands, commands)
            .Add(c => c.Visible, true)
            .Add(c => c.OnExecute, executed.Add));
        var input = palette.Find("[role=combobox]");
        input.Input(localizer["Save"]);
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        var active = palette.Find("[role=option][aria-selected=true]");
        Assert.Equal(active.Id, input.GetAttribute("aria-activedescendant"));
        Assert.Equal(selected.Id, active.GetAttribute("data-command-id"));
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(new[] { "file.saveas", "file.saveas" }, executed);
    }
}
