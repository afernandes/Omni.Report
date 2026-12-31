using System.Collections.ObjectModel;
using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Omni.Localization;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Localization;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportLocalizationTests : BunitContext
{
    [Fact]
    public async Task Preview_EmbeddedCatalogAndHostLookup_LocalizesPromptAndPageWithoutEditingSource()
    {
        Services.AddOmniTranslations<ReportResource>("fr", new Dictionary<string, string>
        {
            ["title.Text"] = "Host title",
            ["range.start"] = "Starting date"
        });
        Services.AddOmniReportLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
        var lookup = ReportTranslationLookup.From(Services.GetRequiredService<IOmniLocalizer<ReportResource>>());
        var calls = new List<string>();
        var language = new Globalization.ReportLanguage("fr-CA")
        {
            Lookup = (key, culture) =>
            {
                calls.Add($"{key}/{culture.Name}");
                return lookup(key, culture);
            }
        };
        var state = new DesignerState(new ReportDefinitionViewModel("Orders"));
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        detail.Elements.Add(new ElementViewModel(DesignerElementKind.Label, "title") { Text = "Orders" });
        var source = state.BuildDefinition() with
        {
            Parameters = new([new Parameters.ReportParameter("Start", typeof(string), "From", "January") { PromptKey = "range.start" }]),
            Translations = new([new Globalization.ReportTranslation("fr-CA", "title.Text", "Orders", "Commandes")])
        };
        var reopened = new DesignerState();
        reopened.Load(new OmniPackageSerializer().SaveToBytes(source));
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, reopened)
            .Add(x => x.ContentLanguage, language));
        await designer.InvokeAsync(() => reopened.CommandPaletteOpen = true);
        var pending = designer.Find(".cmdp-item[data-command-id='view.preview']").ClickAsync(new());
        designer.WaitForAssertion(() => Assert.Contains("Starting date", designer.Find(".pp-label").TextContent));
        await designer.Find(".dlg-modal .btn.primary").ClickAsync(new());
        await pending.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("Commandes", designer.Find(".preview-viewer .page-svg").TextContent);
        Assert.Single(calls, item => item == "range.start/fr");
        var saved = reopened.BuildDefinition();
        Assert.Equal(source.Translations, saved.Translations);
        Assert.Equal("From", saved.Parameters[0].Prompt);
        Assert.Equal("range.start", saved.Parameters[0].PromptKey);
        Assert.Equal("Orders", Assert.IsType<Elements.LabelElement>(saved.Detail.Elements[0]).Text);
    }

    [Theory]
    [InlineData("en-US", "Date")]
    [InlineData("pt-BR", "Data")]
    [InlineData("de-DE", "Date")]
    public void Render_ParameterCulture_LocalizesTypeAndPreservesAuthoredName(string cultureName, string expectedType)
    {
        using var culture = new TestCulture(cultureName);
        Services.AddOmniReportLocalization();
        var parameters = new ObservableCollection<DesignerParameter> { new("Data inicial", DesignerFieldType.Date) };
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters, parameters));

        Assert.Equal("Data inicial", list.Find(".parameter-edit strong").TextContent);
        Assert.Equal(expectedType, list.Find(".parameter-edit small").TextContent);
    }

    [Fact]
    public void Render_SavedReportInTwoLanguages_PreservesTheDefinitionAndFormattedValues()
    {
        Services.AddOmniReportLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState(new ReportDefinitionViewModel("Vendas por região"));
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        detail.Elements.Add(new ElementViewModel(DesignerElementKind.Label, "total") { Text = "Preço: R$ 12,50" });
        var saved = state.Save();

        foreach (var language in new[] { "en-US", "pt-BR" })
        {
            using var culture = new TestCulture(language);
            var reopened = new DesignerState();
            reopened.Load(saved);
            using var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, reopened));

            Assert.Contains("Preço: R$ 12,50", designer.Find(".report-designer").TextContent);
            Assert.Equal("Vendas por região", reopened.Report.Name);
            Assert.Equal(state.BuildDefinition(), reopened.BuildDefinition());
        }
    }

    [Fact]
    public void AddOmniReportLocalization_BundledCatalog_IsCompleteAndRegisteredOnce()
    {
        Services.AddOmniReportLocalization().AddOmniReportLocalization();
        var brazilian = Assert.Single(Services.GetServices<IOmniTranslationProvider<ReportResource>>()
            .OfType<OmniTranslationCatalog<ReportResource>>(), catalog => catalog.Culture.Name == "pt-BR");
        var validator = Services.GetRequiredService<OmniTranslationCatalogValidator<ReportResource>>();

        var result = validator.Validate("pt-BR", brazilian.Translations, requireCompleteCatalog: true);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Render_HostCatalog_LocalizesControlsWhileFormattingUsesCurrentCulture()
    {
        using var culture = new TestCulture("pt-BR");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Services.AddOmniTranslations<ReportResource>("en-US", new Dictionary<string, string>
        {
            ["Date"] = "Calendar date",
            ["Page {0} of {1}"] = "Viewing {0:N2} of {1}"
        });
        Services.AddOmniReportLocalization();
        var localizer = Services.GetRequiredService<IOmniLocalizer<ReportResource>>();
        Assert.Equal("Viewing 1,25 of 2", localizer["Page {0} of {1}", 1.25m, 2]);
        var list = Render<ParametersList>(p => p.Add(x => x.Parameters,
            new ObservableCollection<DesignerParameter> { new("Prazo", DesignerFieldType.Date) }));
        Assert.Equal("Calendar date", list.Find(".parameter-edit small").TextContent);
    }
}
