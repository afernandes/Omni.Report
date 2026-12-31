using Reporting.Elements;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Parameters;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class ComponentContentTests
{
    [Fact]
    public void Localize_FormattedRuns_PreservesBindingsLinksAndNavigation()
    {
        var report = ReportBuilder.Create("Orders")
            .Detail(row => row.Height(15).Text(text => text
                .Literal("Details", run => run.Bold().Action(ElementAction.ToUrl("https://example.org/")))
                .Template("Order {Fields.Id}")
                .Expression("Fields.Price"))
                .Id("info").DocumentMapLabel("Order {Fields.Id}").Bookmark("orders").Bounds(0, 0, 90, 12))
            .Build().Definition;
        var language = new ReportLanguage("fr")
        {
            Lookup = (key, _) => key switch
            {
                "info.Paragraphs.0.Runs.0.Value" => "Détails",
                "info.Paragraphs.0.Runs.1.Value" => "Commande {Fields.Id}",
                "info.DocumentMapLabel" => "Commande {Fields.Id}",
                _ => throw new InvalidOperationException(key)
            }
        };
        var original = Assert.IsType<TextBoxElement>(report.Detail.Elements[0]);
        var localized = Assert.IsType<TextBoxElement>(report.Localize(language).Detail.Elements[0]);
        var runs = localized.Paragraphs[0].Runs;
        Assert.Equal(original.Paragraphs[0].Runs[0] with { Value = "Détails" }, runs[0]);
        Assert.Equal("Commande {Fields.Id}", runs[1].Value);
        Assert.Equal(original.Paragraphs[0].Runs[2], runs[2]);
        Assert.Equal("Commande {Fields.Id}", localized.DocumentMapLabel);
        Assert.Equal("orders", localized.Bookmark);
        Assert.Equal("Details", original.Paragraphs[0].Runs[0].Value);
        Assert.DoesNotContain(report.DiscoverMessages(), m => m.Original == "Fields.Price");
    }

    [Fact]
    public void Localize_Matrix_ResolvesStableKeysAndRejectsMissingArguments()
    {
        var report = ReportBuilder.Create("Orders")
            .Detail(row => row.Height(40).Tablix(t => t.DataSet("Orders")
                .RowGroup("Fields.Region").ColumnGroup("Fields.Month").Corner("Region", "region")
                .Measure("Sales", "Fields.Amount", id: "sales").RowSubtotals()
                .TotalLabels("Subtotal {0}", "Overall").NoRowsMessage("Empty"))
                .Id("matrix").Bounds(0, 0, 120, 40)).Build().Definition;
        var language = new ReportLanguage("fr")
        {
            Lookup = (key, _) => key switch
            {
                "region.Text" => "Région",
                "matrix.Measures.sales.Title" => "Ventes",
                "matrix.SubtotalLabel" => "Missing",
                "matrix.GrandTotalLabel" => "Total",
                "matrix.NoRowsMessage" => "Vide",
                _ => null
            }
        };
        var table = Assert.IsType<TablixElement>(report.Localize(language).Detail.Elements[0]);
        Assert.Equal("Région", Assert.IsType<LabelElement>(table.Cells[0].Content).Text);
        Assert.Equal("Ventes", Assert.Single(table.GetMeasureCells()).MeasureTitle);
        Assert.Equal("Subtotal {0}", table.SubtotalLabel);
        Assert.Equal("Total", table.GrandTotalLabel);
        Assert.Equal("Vide", table.NoRowsMessage);
        Assert.True(Assert.Single(report.DiscoverMessages(), m => m.Key == "matrix.SubtotalLabel").Accepts("Total {0}"));
    }

    [Fact]
    public void Localize_Parameters_PreservesKeysAndRawChoices()
    {
        var report = ReportBuilder.Create("Orders")
            .Parameters(p => p.AddMultiple<string>("Region", ["A/B"], prompt: "Region",
                availableValues: ParameterAvailableValues.FromList(new ParameterValue("A/B", "West")),
                description: "Select", validationMessage: "Required")).Build().Definition;
        var language = new ReportLanguage("fr")
        {
            Lookup = (key, _) => key switch
            {
                "Parameters.Region.Description" => "Choisir",
                "Parameters.Region.ValidationMessage" => "Obligatoire",
                "Parameters.Region.Values.A%2FB.Label" => "Ouest",
                _ => null
            }
        };
        var localized = report.Localize(language).Parameters[0];
        Assert.Equal("Choisir", localized.Description);
        Assert.Equal("Obligatoire", localized.ValidationMessage);
        Assert.Equal(new ParameterValue("A/B", "Ouest"), Assert.Single(localized.AvailableValues!.Values));
        Assert.Equal("Ouest", localized.OptionLabel(new("A/B", "West"), report.BindMessages(language)));
        Assert.Same(report.Parameters[0].DefaultValue, localized.DefaultValue);
    }

    [Fact]
    public void Localize_Watermarks_MatchesCanvasAndSkipsDynamicText()
    {
        var mark = new PageWatermark { Text = new("Draft") };
        var report = ReportDefinition.Empty("Orders");
        report = report with
        {
            PageSetup = report.PageSetup with { Watermark = mark },
            Watermarks = new WatermarkPolicy
            {
                Marks = new([new NamedWatermark("copy", mark),
                    new NamedWatermark("dynamic", mark) { TextExpression = "Parameters.Title" }])
            }
        };
        var language = new ReportLanguage("fr") { Lookup = (_, _) => "Brouillon" };
        var localized = report.Localize(language);
        Assert.Equal(mark.Localize(report.BindMessages(language)), localized.PageSetup.Watermark);
        Assert.Equal("Brouillon", localized.Watermarks!.Marks[0].Appearance.Text!.Value);
        Assert.Equal("Draft", localized.Watermarks.Marks[1].Appearance.Text!.Value);
        Assert.DoesNotContain(report.DiscoverMessages(), m => m.Key.Contains("dynamic", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Details", "{Code.Call()}")]
    [InlineData("Row {Fields.Id}", "Row")]
    [InlineData("Row {Fields.Id}", "Code.Call({Fields.Id})")]
    public void Accepts_ChangedNavigationExpression_RejectsTranslation(string original, string replacement)
    {
        var label = new LabelElement { Text = "Orders", DocumentMapLabel = original };
        Assert.False(Assert.Single(label.DiscoverMessages(), m => m.Key.EndsWith(".DocumentMapLabel",
            StringComparison.Ordinal)).Accepts(replacement));
    }
}
