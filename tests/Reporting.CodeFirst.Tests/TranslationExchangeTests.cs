using System.Text;
using System.Text.Json;
using Reporting.Globalization;
using Reporting.Layout;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class TranslationExchangeTests
{
    [Fact]
    public async Task WithTranslations_PreconfiguredLanguage_PreservesHostAndOriginalTemplate()
    {
        var report = ReportBuilder.Create("Orders")
            .Detail(row => row.Height(10).Label("Orders").Id("title").Bounds(0, 0, 100, 8))
            .Build().WithLanguage(new ReportLanguage("es"));
        var file = new TranslationCatalog([new("title.Text", "Orders")],
            [new("es", "title.Text", "Orders", "Pedidos")]).ExportJson();
        var localized = report.WithTranslations(file);
        Assert.Same(report.DataSources, localized.DataSources);
        Assert.Same(report.Language, localized.Language);
        Assert.Empty(report.TemplateDefinition.Translations);
        var document = await localized.PaginateAsync();
        Assert.Equal("Pedidos", Assert.Single(document.Pages[0].Primitives.OfType<Layout.Primitives.DrawTextPrimitive>()).Text);
    }

    [Fact]
    public void ExportJson_LanguageScope_PreservesBlanksAndPendingTranslations()
    {
        var report = ReportBuilder.Create("Invoice")
            .Translate("pt", "title.Text", "Invoice", "")
            .Translate("es", "title.Text", "Invoice", "Factura")
            .Detail(row => row.Height(20)
                .Label("Invoice").Id("title").Bounds(0, 0, 100, 8)
                .Label("Draft").Id("mark").Bounds(0, 9, 100, 8)).Build().Definition;
        var catalog = report.GetTranslationCatalog();
        var file = catalog.ExportJson();
        Assert.Equal(file, catalog.ExportJson());
        Assert.Equal(4, catalog.ReviewJson(file).Rows.Count);
        var rows = catalog.ReviewJson(catalog.ExportJson("PT")).Rows;
        Assert.All(rows, row => Assert.Equal("pt", row.Language));
        Assert.Equal(TranslationStatus.Missing, rows[0].Status);
        Assert.Null(rows[0].Text);
        Assert.Equal(TranslationStatus.Unchanged, rows[1].Status);
        Assert.Equal("", rows[1].Text);
        Assert.All(catalog.ReviewJson(catalog.ExportJson("de")).Rows, row => Assert.Null(row.Text));
    }

    [Fact]
    public void ImportTranslations_MixedChanges_MergesOnlyAcceptedRowsAndPreservesOriginalReport()
    {
        var report = ReportBuilder.Create("Invoice")
            .Message("price", "Price {0:C2}")
            .Translate("fr", "title.Text", "Invoice", "Facture")
            .Detail(row => row.Height(20)
                .Label("Invoice").Id("title").Bounds(0, 0, 100, 8)
                .Text("Order {Fields.Id}").Id("order").Bounds(0, 9, 100, 8)).Build().Definition;
        var file = """
            {"format":"omni-report-translations","version":1,"entries":[
              {"key":"title.Text","original":"Invoice","language":"fr","text":"Document"},
              {"key":"title.Text","original":"Invoice","language":"es","text":"Factura"},
              {"key":"title.Text","original":"Bill","language":"de","text":"Rechnung"},
              {"key":"deleted","original":"Bill","language":"fr","text":"Facture"},
              {"key":"order.Expression","original":"Order {Fields.Id}","language":"fr","text":"Code.Run({Fields.Id})"},
              {"key":"price","original":"Price {0:C2}","language":"fr","text":"Prix {0:N2}"}
            ]}
            """u8.ToArray();
        var review = report.GetTranslationCatalog().ReviewJson(file);
        Assert.Equal([TranslationStatus.Changed, TranslationStatus.New, TranslationStatus.Outdated,
            TranslationStatus.Orphaned, TranslationStatus.Invalid, TranslationStatus.Invalid],
            review.Rows.Select(row => row.Status));
        var updated = report.ImportTranslations(file, row => row.Status == TranslationStatus.New);
        Assert.Equal("Facture", Assert.Single(report.Translations).Text);
        Assert.Equal(2, updated.Translations.Count);
        Assert.Equal("Factura", updated.BindMessages(new("es-MX")).Text("title.Text", "Invoice"));
        Assert.Equal("Facture", updated.BindMessages(new("fr")).Text("title.Text", "Invoice"));
        Assert.Equal("Document", report.ImportTranslations(file).BindMessages(new("fr")).Text("title.Text", "Invoice"));
        Assert.Throws<InvalidOperationException>(() => review.Apply(row =>
            row.Language == "es" ? throw new InvalidOperationException() : true));
        Assert.Single(report.Translations);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"format":"omni-report-translations","version":2,"entries":[]}""")]
    [InlineData("""{"format":"omni-report-translations","version":1,"version":1,"entries":[]}""")]
    [InlineData("""{"format":"other","version":1,"entries":[]}""")]
    [InlineData("""{"format":"omni-report-translations","version":1,"entries":[],"script":"run"}""")]
    public void ReviewJson_UnsupportedStructure_RejectsEntireFile(string file)
    {
        var catalog = new TranslationCatalog([]);
        Assert.Throws<InvalidDataException>(() => catalog.ReviewJson(Encoding.UTF8.GetBytes(file)));
    }

    [Theory]
    [InlineData("pt-br", "title")]
    [InlineData("fr", " ")]
    [InlineData("en_US", "title")]
    [InlineData("not-a-real-language", "title")]
    public void ReviewJson_InvalidSecondEntry_RejectsEntireFile(string language, string key)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "omni-report-translations",
            version = 1,
            entries = new[]
            {
                new { language = "pt-BR", key = "title", original = "Bill", text = "Conta" },
                new { language, key, original = "Bill", text = "Conta" }
            }
        });
        var catalog = new TranslationCatalog([new("title", "Bill")]);
        Assert.Throws<InvalidDataException>(() => catalog.ReviewJson(bytes));
        Assert.Empty(catalog.Entries);
    }

    [Fact]
    public void ReviewJson_OverLimit_RejectsBeforeParsing()
    {
        var catalog = new TranslationCatalog([]);
        Assert.Throws<InvalidDataException>(() => catalog.ReviewJson(new byte[TranslationJson.MaxBytes + 1]));
    }

    [Fact]
    public void ExportJson_StaleTranslation_DoesNotMarkItReviewed()
    {
        var catalog = new TranslationCatalog([new("title", "New")], [new("es", "title", "Old", "Anterior")]);
        var review = catalog.ReviewJson(catalog.ExportJson());
        Assert.Equal(TranslationStatus.Outdated, Assert.Single(review.Rows).Status);
        Assert.Equal("Old", Assert.Single(review.Apply().Entries).Original);
    }
}
