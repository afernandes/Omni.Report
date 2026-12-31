using System.Globalization;
using Reporting.Elements;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class ReportContentTests
{
    [Fact]
    public void Localize_MovedCellAndIndependentCopy_UsesPersistentContentIdentity()
    {
        var label = new LabelElement { Id = "heading", Text = "Sales" };
        var matrix = new TablixElement
        {
            Cells = new([new TablixCell(2, 3, label), new TablixCell(0, 0, label with { Id = "copy" })])
        };
        var source = ReportDefinition.Empty("Orders");
        source = source with
        {
            Detail = source.Detail with { Elements = new([matrix]) },
            Translations = new([new ReportTranslation("fr", "heading.Text", "Sales", "Ventes")])
        };
        var result = source.Localize(new ReportLanguage("fr"));
        var cells = Assert.IsType<TablixElement>(result.Detail.Elements[0]).Cells;
        Assert.Equal("Ventes", Assert.IsType<LabelElement>(cells[0].Content).Text);
        Assert.Equal("Sales", Assert.IsType<LabelElement>(cells[1].Content).Text);
    }

    [Fact]
    public void Text_ExactLocalTranslation_BeatsHostParentAndTracksMissingOrStaleMessages()
    {
        var issues = new List<TranslationIssue>();
        var messages = new ReportLanguage("fr-CA")
        {
            Lookup = (key, culture) => culture.Name == "fr" && key == "title" ? "Parent" : null,
            Diagnostic = (_, _, issue) => issues.Add(issue)
        }.Bind([
            new("fr-CA", "title", "Invoice", "Facture"),
            new("fr", "note", "Note", ""),
            new("fr", "total", "Previous", "Ignored")
        ]);
        Assert.Equal("Facture", messages.Text("title", "Invoice"));
        Assert.Equal("", messages.Text("note", "Note"));
        Assert.Equal("Total", messages.Text("total", "Total"));
        Assert.Equal("Other", messages.Text("unknown", "Other"));
        Assert.Equal([TranslationIssue.Outdated, TranslationIssue.Missing], issues);
    }

    [Theory]
    [InlineData("Changed {Fields.Amount:C}")]
    [InlineData("Code.Run({Fields.Amount:N2})")]
    [InlineData("{Fields.Amount:N2} {Fields.Amount:N2}")]
    [InlineData("{Fields.Amount:N2")]
    public async Task PaginateAsync_InvalidHostTranslation_FallsBackToReviewedTemplate(string invalid)
    {
        var issues = new List<TranslationIssue>();
        var language = new ReportLanguage("de-DE", "en-US")
        {
            Lookup = (key, culture) => culture.Name == "de-DE" ? invalid : null,
            Diagnostic = (_, _, issue) => issues.Add(issue)
        };
        var report = ReportBuilder.Create("Invoice")
            .Translate("de", "cost.Expression", "Cost {Fields.Amount:N2}", "{Fields.Amount:N2} EUR")
            .DataSource("Lines", new[] { new { Amount = 1234.50m } })
            .DetailDataSet("Lines")
            .Detail(d => d.Height(8).Text("Cost {Fields.Amount:N2}").Id("cost").At(0, 0).Size(80, 8))
            .Build();
        var page = Assert.Single((await report.WithLanguage(language).PaginateAsync()).Pages);
        Assert.Equal("1,234.50 EUR", Assert.Single(page.Primitives.OfType<DrawTextPrimitive>()).Text);
        Assert.Equal([TranslationIssue.Invalid], issues);
    }

    [Fact]
    public async Task WithLanguage_ConcurrentRuns_KeepParametersCurrencyAndTemplateIsolated()
    {
        var ui = CultureInfo.CurrentUICulture;
        const string template = "Cost {Parameters.Amount:C2} on {Parameters.Day:yyyy-MM-dd}";
        var report = ReportBuilder.Create("Billing").Language("pt-BR")
            .Parameters(p => p.Add<decimal>("Amount", "Price", 1234.50m)
                .Add<DateTime>("Day", "Date", new DateTime(2026, 3, 1)))
            .Translate("en", "title.Text", "Bill", "Invoice")
            .Translate("en", "Parameters.Amount.Prompt", "Price", "Amount")
            .Translate("en", "line.Expression", template, "{Parameters.Day:yyyy-MM-dd} cost {Parameters.Amount:C2}")
            .Detail(d => d.Height(16).Label("Bill").Id("title").At(0, 0).Size(50, 6)
                .Text(template).Id("line").At(0, 7).Size(140, 7)).Build();
        var language = new ReportLanguage("en-GB", "en-US");
        var localized = report.Definition.Localize(language);
        Assert.Equal("Amount", localized.Parameters[0].Prompt);
        Assert.Equal(1234.50m, localized.Parameters[0].DefaultValue);
        var pages = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
            (await (i % 2 == 0 ? report.WithLanguage(language) : report).PaginateAsync())
                .Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).ToArray())));
        for (int i = 0; i < pages.Length; i++)
        {
            Assert.Equal(i % 2 == 0 ? "Invoice" : "Bill", pages[i][0]);
            Assert.Contains(i % 2 == 0 ? "1,234.50" : "1.234,50", pages[i][1]);
            Assert.Contains("R$", pages[i][1]);
            Assert.StartsWith(i % 2 == 0 ? "2026-03-01 cost" : "Cost", pages[i][1]);
        }
        Assert.Same(ui, CultureInfo.CurrentUICulture);
        Assert.Equal("Price", report.Definition.Parameters[0].Prompt);
        Assert.Equal("pt-BR", report.Definition.ResolveCulture()?.Name);
    }

    [Fact]
    public async Task PaginateAsync_LongerTranslation_GrowsRowsBeforePageBreaks()
    {
        var calls = 0;
        var language = new ReportLanguage("fr")
        {
            Lookup = (_, _) =>
            {
                calls++;
                return string.Concat(Enumerable.Repeat("Long label ", 10)) + "{Fields.Number}";
            }
        };
        var report = ReportBuilder.Create("Orders")
            .DataSource("Orders", Enumerable.Range(1, 25).Select(number => new { Number = number }).ToArray())
            .DetailDataSet("Orders")
            .Detail(d => d.Height(6).CanGrow().Text("Row {Fields.Number}").Id("row")
                .At(0, 0).Size(36, 6).WordWrap().ElementCanGrow()).Build();
        var source = await report.PaginateAsync();
        var translated = await report.WithLanguage(language).PaginateAsync();
        Assert.Equal(1, calls);
        Assert.True(translated.Pages.Count > source.Pages.Count);
        var rows = translated.Pages.SelectMany(p => p.Primitives.OfType<DrawTextPrimitive>()).ToList();
        Assert.Equal(25, rows.Count);
        Assert.EndsWith("25", rows[^1].Text);
    }
}
