using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Serialization;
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
    public void Import_InvalidThenValidFile_ExportsExactVersionWithoutChangingCatalog()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var catalog = Catalog("North");
        var report = new ReportDefinitionViewModel("Preview");
        var dialog = Render<ReportThemeDialog>(p => p.Add(x => x.Report, report)
            .Add(x => x.Catalog, catalog).Add(x => x.AllowImport, true));
        var upload = dialog.FindComponent<InputFile>();
        upload.UploadFiles(InputFileContent.CreateFromText("{}", "invalid.json"));
        dialog.WaitForAssertion(() => Assert.Contains("Invalid theme", dialog.Find("[role=alert]").TextContent));
        var local = new ReportTheme("Preview", "3", new Dictionary<string, Style>
        {
            ["Title"] = new Style(BackgroundColor: Color.Red)
        });
        var bytes = ReportThemeSerializer.Save(local);
        upload.UploadFiles(InputFileContent.CreateFromBinary(bytes, "preview.theme.json"));
        dialog.WaitForAssertion(() => Assert.Contains("Imported", dialog.FindAll(".choice").Last().TextContent));
        Assert.Empty(dialog.FindAll("[role=alert]"));
        dialog.FindAll(".choice").First().Click();
        Assert.Empty(dialog.FindAll(".samples .sample"));
        dialog.FindAll(".choice").Last().Click();
        dialog.Find(".export").Click();
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        Assert.Equal(bytes, Assert.IsType<byte[]>(download.Arguments.Last()));
        Assert.Single(catalog.Themes);
        Assert.Empty(report.NamedStyleNames);
    }

    [Fact]
    public void Export_LocalDeclarations_PreservesDefaultsAndRejectsMissingParents()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var report = new ReportDefinitionViewModel("Preview");
        report.SetNamedStyle("Body", new Style(WordWrap: false));
        var dialog = Render<ReportThemeDialog>(p => p.Add(x => x.Report, report));
        dialog.Find(".export").Click();
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        var theme = ReportThemeSerializer.Load(Assert.IsType<byte[]>(download.Arguments.Last()));
        Assert.False(theme.Styles["Body"].WordWrap);
        report.SetNamedStyle("Body", new Style(BasedOn: "Missing"));
        var invalid = Render<ReportThemeDialog>(p => p.Add(x => x.Report, report));
        invalid.Find(".export").Click();
        Assert.Contains("Unable to export", invalid.Find("[role=alert]").TextContent);
        Assert.Single(JSInterop.Invocations["omniViewer.download"]);
    }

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
