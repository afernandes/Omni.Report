using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportThemeDialogTests : BunitContext
{
    private static ReportThemeCatalog Catalog(string company) => new(company,
    [
        new ReportTheme("Brand", "2", new Dictionary<string, Style>
        {
            ["Body"] = new Style(ForeColor: Color.Blue)
        })
    ]);

    [Fact]
    public void Select_CatalogVersion_ShowsEffectiveSampleWithoutChangingTemplate()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var report = new ReportDefinitionViewModel("Test");
        report.SetNamedStyle("Body", new Style(WordWrap: false));
        var catalog = Catalog("North");
        ReportTheme? selected = null;
        var dialog = Render<ReportThemeDialog>(p => p.Add(x => x.Report, report)
            .Add(x => x.Catalog, catalog).Add(x => x.OnApply, theme => selected = theme));
        Assert.Empty(dialog.FindAll("input[type=file]"));
        var choice = dialog.FindAll(".choice").Last();
        Assert.Contains("v2", choice.TextContent);
        choice.Click();
        Assert.Null(selected);
        dialog.Find(".dlg-foot .primary").Click();
        Assert.Same(catalog.Themes.Single(), selected);
        Assert.Null(report.Build().NamedStyles["Body"].ForeColor);
    }

    [Fact]
    public async Task PreviewTheme_CatalogSwitch_ClearsAllTabsAndKeepsSavedDefinitionUnthemed()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        var catalog = Catalog("North");
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state).Add(x => x.ThemeCatalog, catalog));
        var initial = state.BuildDefinition();
        state.Report.SetPreviewTheme(catalog.Themes.Single());
        Assert.Equal(Color.Blue, state.Report.PreviewStyles["Body"].ForeColor);
        Assert.Equal(initial, state.BuildDefinition());
        await designer.InvokeAsync(() => state.OpenNewDocument("Second"));
        state.Report.SetPreviewTheme(catalog.Themes.Single());
        designer.Render(p => p.Add(x => x.ThemeCatalog, Catalog("South")));
        Assert.All(state.Tabs, tab => Assert.Null(tab.Report.PreviewTheme));
    }
}
