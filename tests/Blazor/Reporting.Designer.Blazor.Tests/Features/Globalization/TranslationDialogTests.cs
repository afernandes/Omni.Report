using Bunit;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TranslationDialogTests : BunitContext
{
    [Fact]
    public void Load_ComponentCaptions_RoundTripsCatalogAndAuthoredProperties()
    {
        var report = ReportDefinition.Empty("Orders");
        var source = report with
        {
            Parameters = new([new Reporting.Parameters.ReportParameter("Region", typeof(string), "Region")
            {
                Description = "Select a region",
                ValidationMessage = "Required"
            }]),
            Detail = report.Detail with
            {
                Elements = new([
                    new ChartElement { Id = "chart", Title = "Sales", CategoryAxisTitle = "Year", ValueAxisTitle = "Price" },
                    new GaugeElement { Id = "gauge", Title = "Progress" },
                    new IndicatorElement { Id = "status", Title = "Trend" }
                ])
            },
            Translations = new([
                new("fr", "chart.CategoryAxisTitle", "Year", "Année"),
                new("fr", "gauge.Title", "Progress", "Progression"),
                new("fr", "status.Title", "Trend", "Tendance"),
                new("fr", "Parameters.Region.ValidationMessage", "Required", "Obligatoire")
            ])
        };
        var state = new DesignerState();
        state.Load(new OmniPackageSerializer().SaveToBytes(source));
        var reopened = state.BuildDefinition();
        var localized = reopened.Localize(new Reporting.Globalization.ReportLanguage("fr"));
        var chart = Assert.IsType<ChartElement>(localized.Detail.Elements[0]);
        Assert.Equal("Année", chart.CategoryAxisTitle);
        Assert.Equal("Price", chart.ValueAxisTitle);
        Assert.Equal("Progression", Assert.IsType<GaugeElement>(localized.Detail.Elements[1]).Title);
        Assert.Equal("Tendance", Assert.IsType<IndicatorElement>(localized.Detail.Elements[2]).Title);
        Assert.Equal("Select a region", localized.Parameters[0].Description);
        Assert.Equal("Obligatoire", localized.Parameters[0].ValidationMessage);
        Assert.Equal("Required", reopened.Parameters[0].ValidationMessage);
    }

    [Fact]
    public void Apply_ImportedDraft_CommitsAllLanguagesAsOneUndoableChange()
    {
        var state = new DesignerState();
        var source = ReportDefinition.Empty("Orders");
        var label = new LabelElement { Id = "title", Text = "Orders" };
        source = source with { Detail = source.Detail with { Elements = new([label]) } };
        state.LoadDefinition(source);
        var sender = source with
        {
            Translations = new([
                new("fr", "title.Text", "Orders", "Commandes"),
                new("es", "title.Text", "Orders", "Pedidos")
            ])
        };
        var draft = new Components.TranslationDraft(state.BuildDefinition());
        var review = draft.Catalog().ReviewJson(sender.GetTranslationCatalog().ExportJson());
        draft.Merge(review.Apply());
        Assert.Empty(state.BuildDefinition().Translations);
        draft.Apply(state);
        var applied = state.BuildDefinition();
        Assert.Equal(2, applied.Translations.Count);
        state.History.Undo();
        Assert.Empty(state.BuildDefinition().Translations);
        state.History.Redo();
        Assert.Equal(applied.Translations, state.BuildDefinition().Translations);
    }

    [Theory]
    [InlineData("Tr()")]
    [InlineData("ReportLanguage(1)")]
    [InlineData("ReportCulture(1)")]
    public void Validate_IncorrectTranslationSignature_ReportsAnError(string expression)
    {
        Assert.NotNull(ExpressionValidator.Validate("{" + expression + "}", [], []));
    }

    [Fact]
    public async Task Apply_NamedMessage_PersistsOriginalAndTranslationWithUndo()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.LoadDefinition(ReportDefinition.Empty("Orders"));
        var view = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        await view.InvokeAsync(() => state.CommandPaletteOpen = true);
        await view.Find("[data-command-id='report.globalization']").ClickAsync(new());
        view.Find(".new-language").Input("fr");
        view.Find(".language-bar .btn").Click();
        view.Find(".new-message").Click();
        view.Find(".message-key").Change("order.summary");
        view.Find(".message-original").Change("Order {0}");
        view.Find(".save-message").Click();
        view.Find(".target").Input("Order {1}");
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
        view.Find(".target").Input("Purchase {0}");
        view.Find(".dlg-foot .primary").Click();
        Assert.Equal("Purchase A", state.BuildDefinition().BindMessages(new("fr")).Tr("order.summary", "A"));
        await view.InvokeAsync(() => state.History.Undo());
        Assert.Empty(state.BuildDefinition().Messages);
        Assert.Empty(state.BuildDefinition().Translations);
    }

    [Fact]
    public async Task Apply_TranslatedTemplate_ValidatesAndCommitsOneUndoableEdit()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        var report = ReportDefinition.Empty("Orders");
        var box = new TextBoxElement { Id = "cost", Expression = "Cost {Fields.Amount:C2}" };
        state.LoadDefinition(report with { Detail = report.Detail with { Elements = new([box]) } });
        var view = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        await view.InvokeAsync(() => state.CommandPaletteOpen = true);
        await view.Find("[data-command-id='report.globalization']").ClickAsync(new());
        view.Find(".new-language").Input("fr-CA");
        view.Find(".language-bar .btn").Click();
        view.Find(".target").Input("Cost {Fields.Amount:N2}");
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
        Assert.Empty(state.BuildDefinition().Translations);
        view.Find(".target").Input("Price {Fields.Amount:C2}");
        view.Find(".dlg-foot .primary").Click();
        var updated = state.BuildDefinition();
        Assert.Equal("Price {Fields.Amount:C2}", Assert.Single(updated.Translations).Text);
        Assert.Equal("cost.Expression", Assert.Single(updated.DiscoverMessages()).Key);
        await view.InvokeAsync(() => state.History.Undo());
        Assert.Empty(state.BuildDefinition().Translations);
        await view.InvokeAsync(() => state.History.Redo());
        Assert.Equal(updated.Translations, state.BuildDefinition().Translations);
    }

    [Fact]
    public async Task Cancel_EmptyLanguageAndEditedValue_DiscardsChanges()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        var source = ReportDefinition.Empty("Orders") with
        {
            TranslationLanguages = new(["pt-BR"]),
            Parameters = new([new Parameters.ReportParameter("Start", typeof(string), "From")])
        };
        state.Load(new OmniPackageSerializer().SaveToBytes(source));
        var view = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        await view.InvokeAsync(() => state.CommandPaletteOpen = true);
        await view.Find("[data-command-id='report.globalization']").ClickAsync(new());
        view.Find(".target").Input("Start date");
        view.Find(".dlg-foot .btn:not(.primary)").Click();
        Assert.Empty(state.BuildDefinition().Translations);
        Assert.Equal("pt-BR", Assert.Single(state.BuildDefinition().TranslationLanguages));
    }
}
