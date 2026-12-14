using Bunit;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions.Lua;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportCodeWorkspaceTests : BunitContext
{
    public ReportCodeWorkspaceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupVoid("omniMonaco.mount", _ => true).SetException(new JSException("Offline"));
    }

    [Fact]
    public void Edit_EmptyReport_AddsRootModuleAndSupportsUndo()
    {
        using var tab = new DocumentTab("Shipping", new ReportDefinitionViewModel("Shipping"));
        var editor = Render<ReportCodeWorkspace>(p => p.Add(x => x.Tab, tab)
            .Add(x => x.Providers, [new LuaScriptProvider()]));
        Assert.Empty(tab.Report.Scripts);
        editor.Find("textarea").Input("return 42");
        Assert.Equal("return 42", Assert.Single(tab.Report.Build().Scripts).Source);
        Assert.All(tab.Report.Bands, band => Assert.Empty(band.Elements));
        editor.FindAll("button").Single(button => button.TextContent.Contains("Validate code")).Click();
        Assert.Contains("Syntax is valid.", editor.Markup);
        tab.History.Undo();
        Assert.Empty(tab.Report.Scripts);
    }

    [Fact]
    public void Open_UnsupportedVersion_PreservesReadOnlyModule()
    {
        using var tab = new DocumentTab("Shipping", new ReportDefinitionViewModel("Shipping"));
        tab.Report.Scripts = Reporting.Common.EquatableArray.Create(new ReportScript("Future", "lua", "future source", 2));
        var editor = Render<ReportCodeWorkspace>(p => p.Add(x => x.Tab, tab)
            .Add(x => x.Providers, [new LuaScriptProvider()]));
        Assert.True(editor.Find("textarea").HasAttribute("readonly"));
        Assert.Contains("Source is read-only", editor.Markup);
        Assert.DoesNotContain("Validate code", editor.Markup);
    }
}
