using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class ReportThemeTests
{
    private static ReportTheme Theme(Color color, string version = "1") =>
        new("Brand", version, new Dictionary<string, Style>
        {
            ["Body"] = new Style(ForeColor: color, Font: new Font("Inter", 14)),
            ["Amount"] = new Style(BasedOn: "Body", HorizontalAlignment: HorizontalAlignment.Left)
        });

    private static Report Template() => ReportBuilder.Create("Payments")
        .NamedStyle("Number", s => s with { HorizontalAlignment = HorizontalAlignment.Right })
        .NamedStyle("Amount", s => s with { BasedOn = "Number" })
        .Detail(d => d.Height(12).Text("42").Bounds(0, 0, 80, 10).BasedOn("Amount")
            .ConditionalFormat("true", Style.Default.WithFontStyle(FontStyle.Bold)))
        .Build();

    [Fact]
    public async Task WithTheme_ConcurrentCompaniesAndVersions_IsolatesRenderedOutputAndCache()
    {
        var template = Template();
        var north = new ReportThemeCatalog("North", [Theme(Color.Blue), Theme(Color.Red, "2")]);
        var south = new ReportThemeCatalog("South", [Theme(Color.Red)]);
        await Task.WhenAll(Enumerable.Range(0, 24).Select(i => Task.Run(async () =>
        {
            var catalog = i % 3 == 0 ? south : north;
            var version = i % 3 == 2 ? "2" : "1";
            var run = template.WithTheme(catalog, "Brand", version);
            var document = await run.PaginateAsync();
            var text = Assert.Single(document.Pages[0].Primitives.OfType<DrawTextPrimitive>());
            Assert.Equal(i % 3 == 1 ? Color.Blue : Color.Red, text.Style.ForeColor);
            Assert.Equal(new Font("Inter", 14, FontStyle.Bold), text.Style.Font);
            Assert.Equal(HorizontalAlignment.Right, run.Definition.NamedStyles["Amount"].HorizontalAlignment);
            Assert.Same(run.Definition, catalog.Resolve(template.Definition, "Brand", version));
        })));
        Assert.Null(template.Definition.NamedStyles["Amount"].ForeColor);
        Assert.NotSame(north.Resolve(template.Definition, "Brand", "1"), north.Resolve(Template().Definition, "Brand", "1"));
    }

    [Fact]
    public void WithTheme_SwitchingCompany_UsesOriginalTemplateAndPreservesLocalEdits()
    {
        var template = Template();
        var first = template.WithTheme(new ReportThemeCatalog("A", [Theme(Color.Red)]), "Brand", "1");
        Assert.Same(template.Definition, first.TemplateDefinition);
        var edited = first.WithStyles(styles => styles.Set("Number", new Style(Format: "N2")));
        var second = edited.WithTheme(new ReportThemeCatalog("B", [Theme(Color.Blue)]), "Brand", "1");
        Assert.Equal(Color.Blue, second.Definition.NamedStyles["Amount"].ForeColor);
        Assert.Equal("N2", second.Definition.NamedStyles["Amount"].Format);
        Assert.Null(second.TemplateDefinition.NamedStyles["Amount"].ForeColor);
    }

    [Fact]
    public void Resolve_MissingVersion_RequiresExplicitFallbackWithDiagnostic()
    {
        var catalog = new ReportThemeCatalog("North", [Theme(Color.Blue)]);
        var definition = Template().Definition;
        Assert.Throws<KeyNotFoundException>(() => catalog.Resolve(definition, "Brand", "2"));
        var messages = new List<string>();
        Assert.Same(definition, catalog.Resolve(definition, "Brand", "2", messages.Add));
        Assert.Contains("Brand", Assert.Single(messages));
        Assert.Throws<ArgumentException>(() => new ReportThemeCatalog("North", [Theme(Color.Red), Theme(Color.Blue)]));
    }

    [Fact]
    public void Compose_ReportResetsAndPartialOverrides_WinOverThemeDefaults()
    {
        var report = Template().WithStyles(styles => styles.Set("Amount",
            new Style(BasedOn: "Number").WithFontStyle(FontStyle.Italic).RestoreDefaults(StyleReset.ForeColor)));
        var applied = ReportThemeCatalog.Apply(report.Definition, Theme(Color.Blue));
        var amount = applied.NamedStyles["Amount"];
        Assert.Null(amount.ForeColor);
        Assert.Equal(HorizontalAlignment.Right, amount.HorizontalAlignment);
        Assert.Equal(new Font("Inter", 14, FontStyle.Italic), amount.Font);
        Assert.Contains(ReportThemeCatalog.Changes(report.Definition, Theme(Color.Blue)), change =>
            change.ElementId == report.Definition.Detail.Elements.Single().Id);
    }

    [Fact]
    public void Load_ExportedTheme_RetainsPartialDeclarationsAndInheritance()
    {
        var theme = new ReportTheme("Brand", "2", new Dictionary<string, Style>
        {
            ["Body"] = Style.Default.WithFontStyle(FontStyle.Bold),
            ["Amount"] = new Style(BasedOn: "Body", WordWrap: false).RestoreDefaults(StyleReset.BackgroundColor)
        });
        var bytes = ReportThemeSerializer.Save(theme);
        var copy = ReportThemeSerializer.Load(bytes);
        Assert.Equal(theme.Styles, copy.Styles);
        Assert.Equal(bytes, ReportThemeSerializer.Save(copy));
    }

    [Theory]
    [InlineData("""{"Body":{"basedOn":"Body"}}""")]
    [InlineData("""{"Body":{"basedOn":"Unknown"}}""")]
    [InlineData("""{"Body":{"script":"ignored"}}""")]
    [InlineData("""{"Body":{"backgroundImage":{"expression":"Fields.Url"}}}""")]
    [InlineData("""{"Body":{},"Body":{}}""")]
    [InlineData("""{"Body":{"font":{"size":-1}}}""")]
    public void Load_InvalidTheme_RejectsDocument(string styles)
    {
        var json = $$$"""{"format":"omni-report-theme","schemaVersion":1,"id":"Brand","version":"1","styles":{{{styles}}} }""";
        Assert.Throws<InvalidDataException>(() => ReportThemeSerializer.Load(System.Text.Encoding.UTF8.GetBytes(json)));
    }
}
