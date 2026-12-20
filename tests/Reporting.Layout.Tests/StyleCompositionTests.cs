using Reporting.Layout.Analysis;
using Reporting.Bands;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class StyleCompositionTests
{
    [Fact]
    public async Task PaginateAsync_ColorOnlyRule_PreservesAlignmentAndWrapping()
    {
        var box = new TextBoxElement
        {
            Expression = "42",
            Bounds = new(0.Mm(), 0.Mm(), 50.Mm(), 10.Mm()),
            Style = new Style(HorizontalAlignment: HorizontalAlignment.Right,
                VerticalAlignment: VerticalAlignment.Bottom, WordWrap: false),
            ConditionalFormats = new([new ConditionalFormat("1 = 1", new Style(ForeColor: Color.Red))])
        };
        var report = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = ReportDefinition.Empty("Probe") with { Detail = new DetailBand(15.Mm(), new([box])) },
            DataSources = new DataSourceRegistry()
        });
        var text = Assert.Single(report.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Style;
        Assert.Equal(Color.Red, text.ForeColor);
        Assert.Equal(HorizontalAlignment.Right, text.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Bottom, text.VerticalAlignment);
        Assert.False(text.WordWrap);
    }

    [Fact]
    public void Resolve_PartialOverrides_PreserveUnrelatedAttributesAcrossLevels()
    {
        var border = Border.Uniform(BorderLineStyle.Solid, 1.Mm(), Color.Black);
        var parent = new Style(Font: new Font("Inter", 18, FontStyle.Italic), Border: border,
            BackgroundColor: Color.Red, Format: "C2", WordWrap: false);
        var child = new Style(BasedOn: "Base").WithFontStyle(FontStyle.Bold)
            .WithBorder(Border.None, BorderEdges.Top).RestoreDefaults(StyleReset.BackgroundColor);
        var resolver = new NamedStyleResolver(new Dictionary<string, Style> { ["Base"] = parent, ["Child"] = child });
        var local = new Style(BasedOn: "Child", WordWrap: true);
        var result = resolver.Resolve(local);
        Assert.Equal(new Font("Inter", 18, FontStyle.Italic | FontStyle.Bold), result.Font);
        Assert.Equal(border with { Top = BorderSide.None }, result.Border);
        Assert.Null(result.BackgroundColor);
        Assert.True(result.WordWrap);
        Assert.False(resolver.Resolve(local with { LocalWordWrap = null }).WordWrap);
        var reset = local.RestoreDefaults(StyleReset.Format);
        Assert.Null(resolver.Resolve(reset).Format);
        Assert.Equal("C2", resolver.Resolve(reset.Inherit(StyleReset.Format)).Format);
        Assert.Equal(parent.Font, resolver.Resolve(local.WithFontStyle(FontStyle.Bold, false)).Font);
    }

    [Fact]
    public async Task PaginateAsync_CyclicNamedStyles_ReportsPathAndRejectsPagination()
    {
        var definition = ReportDefinition.Empty("Cycle") with
        {
            NamedStyles = new(new Dictionary<string, Style>
            {
                ["Root"] = new Style(BasedOn: "A"),
                ["A"] = new Style(BasedOn: "B"),
                ["B"] = new Style(BasedOn: "A")
            })
        };
        var issue = Assert.Single(new ReportAnalyzer().Analyze(definition), i => i.Code == "STYLE002");
        Assert.Equal(IssueSeverity.Error, issue.Severity);
        Assert.Contains("A -> B -> A", issue.Message);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new ReportPaginator().PaginateAsync(new PaginationRequest
            {
                Definition = definition,
                DataSources = new DataSourceRegistry()
            }));
        Assert.Contains(issue.Message, error.Message);
    }

    [Fact]
    public async Task PaginateAsync_FontSizeExpressionAndRule_PreserveInheritedFamilyAndFlags()
    {
        var box = new TextBoxElement
        {
            Expression = "42",
            Bounds = new(0.Mm(), 0.Mm(), 50.Mm(), 10.Mm()),
            Style = new Style(BasedOn: "Body"),
            PropertyExpressions = new(new Dictionary<string, string> { ["Style.Font.Size"] = "14" }),
            ConditionalFormats = new([new ConditionalFormat("1 = 1", Style.Default.WithFontStyle(FontStyle.Bold))])
        };
        var definition = ReportDefinition.Empty("Expressions") with
        {
            NamedStyles = new(new Dictionary<string, Style> { ["Body"] = new Style(Font: new Font("Inter", 9, FontStyle.Italic)) }),
            Detail = new DetailBand(15.Mm(), new([box]))
        };
        var report = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = definition,
            DataSources = new DataSourceRegistry()
        });
        var text = Assert.Single(report.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Style;
        Assert.Equal(new Font("Inter", 14, FontStyle.Italic | FontStyle.Bold), text.Font);
    }

    [Fact]
    public async Task TestConditionalFormatsAsync_OrderedRules_MatchesPaginationByRecord()
    {
        ConditionalFormat[] rules =
        [
            new("MissingFunction()", Style.Default, Enabled: false, StopIfTrue: true),
            new("Fields.Total > 20", new Style(ForeColor: Color.Red), StopIfTrue: true),
            new("true", Style.Default.WithFontStyle(FontStyle.Bold))
        ];
        var box = new TextBoxElement
        {
            Id = "amount",
            Expression = "Fields.Total",
            Bounds = new(0.Mm(), 0.Mm(), 50.Mm(), 8.Mm()),
            ConditionalFormats = new(rules)
        };
        var report = ReportDefinition.Empty("Rules") with
        {
            Detail = new DetailBand(10.Mm(), new([box]), DataSetName: "Vendas")
        };
        var paginator = new ReportPaginator();
        var request = TestData.BuildRequest(report, TestData.ThreeRows());
        var first = await paginator.TestConditionalFormatsAsync(request, box.Id, rules);
        var second = await paginator.TestConditionalFormatsAsync(request, box.Id, rules, 1);
        Assert.Equal(3, first.Records.Count);
        Assert.Null(first.BaseStyle!.Font);
        Assert.Equal(FontStyle.Bold, first.EffectiveStyle!.Font!.Style);
        Assert.Equal(2, Assert.Single(first.MatchedRules));
        Assert.Equal(1, Assert.Single(second.MatchedRules));
        Assert.Equal(Color.Red, second.EffectiveStyle!.ForeColor);
        Assert.Null(second.EffectiveStyle.Font);
        var output = await paginator.PaginateAsync(request);
        var texts = output.Pages[0].Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(first.EffectiveStyle!.Font, texts[0].Style.Font);
        Assert.Equal(second.EffectiveStyle.ForeColor, texts[1].Style.ForeColor);
    }

    [Fact]
    public void Resolve_CycleEnteredFromDifferentNodes_UsesStableDirectedPath()
    {
        foreach (string entry in new[] { "Z", "A", "B" })
        {
            var styles = new Dictionary<string, Style>
            {
                ["Entry"] = new Style(BasedOn: entry),
                ["A"] = new Style(BasedOn: "Z"),
                ["Z"] = new Style(BasedOn: "B"),
                ["B"] = new Style(BasedOn: "A")
            };
            var errors = new List<string>();
            _ = new NamedStyleResolver(styles, errors.Add);
            Assert.Equal("Named style cycle: A -> Z -> B -> A.", Assert.Single(errors));
        }
    }
}
