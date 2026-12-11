using System.Collections.ObjectModel;
using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Omni.Localization;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Localization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportLocalizationTests : BunitContext
{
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
