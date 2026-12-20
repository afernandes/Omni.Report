using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Layout.Tabular;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class ConditionalRuleContextTests
{
    [Fact]
    public void ConditionalFormat_TwoArguments_PreservesDeconstructionAndEvaluationDefaults()
    {
        var red = new Style(ForeColor: Color.Red);
        var report = ReportBuilder.Create("Amounts")
            .Detail(d => d.Height(8).Text("1").ConditionalFormat("true", red)).Build();
        var rule = Assert.Single(report.Definition.Detail.Elements.Single().ConditionalFormats);
        var (expression, style) = rule;
        Assert.Equal("true", expression);
        Assert.Equal(red, style);
        Assert.Equal(new ConditionalFormat(expression, style), rule);
        Assert.True(rule.Enabled);
        Assert.False(rule.StopIfTrue);
    }

    [Fact]
    public async Task PaginateAsync_AlternatingBandWithGrowingText_RepeatsHeaderAndFillsActualHeight()
    {
        var rows = Enumerable.Range(1, 40).Select(i => new { Amount = -i, Description = "Large item with a long description" });
        var report = ReportBuilder.Create("Alternating rows")
            .DataSource("Items", rows).DetailDataSet("Items")
            .PageHeader(b => b.Height(10).Label("Items").Bounds(0, 0, 35, 8))
            .Detail(b => b.Height(5)
                .Band.BackgroundColor(Color.White)
                .Band.ConditionalFormat("RowNumber() % 2 = 0", new Style(BackgroundColor: Color.Blue))
                .Text("Fields.Description").Bounds(0, 0, 34, 5).ElementCanGrow()
                .ConditionalFormat("Fields.Amount < 0", new Style(Font: new Font("Arial", 15)))
                .ConditionalFormat("true", new Style(ForeColor: Color.Red)))
            .Build();
        IReportSerializer[] formats = [new RepJsonSerializer(), new RepxSerializer(), new OmniJsonSerializer(), new OmniPackageSerializer()];
        foreach (var format in formats)
        {
            var definition = format.LoadFromBytes(format.SaveToBytes(report.Definition));
            Assert.Equal(report.Definition.Detail.ConditionalFormats, definition.Detail.ConditionalFormats);
            var output = await new ReportPaginator().PaginateAsync(new PaginationRequest
            {
                Definition = definition,
                DataSources = report.DataSources
            });
            Assert.True(output.Pages.Count > 1);
            int index = 0;
            foreach (var page in output.Pages)
            {
                var texts = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
                Assert.Equal("Items", texts[0].Text);
                var fills = page.Primitives.OfType<DrawRectanglePrimitive>().Where(p => p.IsBackground).ToArray();
                Assert.Equal(texts.Length - 1, fills.Length);
                for (int i = 0; i < fills.Length; i++)
                {
                    var text = texts[i + 1];
                    Assert.Equal(Color.Red, text.Style.ForeColor);
                    Assert.Equal(15, text.Style.Font.Size);
                    Assert.True(text.Bounds.Height.ToMm() > 5);
                    Assert.Equal(text.Bounds.Height, fills[i].Bounds.Height);
                    Assert.Equal(index++ % 2 == 0 ? Color.White : Color.Blue, fills[i].Fill!.Color);
                }
            }
            Assert.Equal(40, index);
        }
    }

    [Fact]
    public async Task TestConditionalFormatsAsync_MatrixAggregates_UsesValueAndLastWriterForEachProperty()
    {
        var data = new[]
        {
            new { Region = "A", Store = "One", Month = "Jan", Amount = -20m },
            new { Region = "A", Store = "Two", Month = "Jan", Amount = 5m },
            new { Region = "B", Store = "Three", Month = "Jan", Amount = 2m }
        };
        ConditionalFormat[] rules =
        [
            new("Value < 0", new Style(ForeColor: Color.Blue).WithFontStyle(FontStyle.Italic)),
            new("Fields.Value < -10", new Style(ForeColor: Color.Red), StopIfTrue: true),
            new("true", new Style(ForeColor: Color.Green))
        ];
        var report = ReportBuilder.Create("Amounts").DataSource("Sales", data)
            .Detail(b => b.Height(20).Tablix(t => t.RowGroup("Fields.Region").RowGroup("Fields.Store")
                .ColumnGroup("Fields.Month").RowSubtotals().ColumnSubtotals()
                .Measure("Revenue", "Fields.Amount", conditionalFormats: rules))
                .Bounds(0, 0, 150, 20)).Build();
        var validator = new LayoutExpressionValidator(report.Definition, new Dictionary<string, object?>(), new ExpressionCompiler());
        Assert.Empty(validator.Validate());
        var table = Assert.IsType<TablixElement>(report.Definition.Detail.Elements[0]);
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var paginator = new ReportPaginator();
        var output = await paginator.PaginateAsync(request);
        var cells = output.Pages.SelectMany(page => page.Primitives).OfType<DrawTextPrimitive>()
            .Where(text => text.SemanticValue is decimal).ToArray();
        Assert.Contains(cells, c => c.RowRole == RowKind.Subtotal && Equals(c.SemanticValue, -15m));
        Assert.Contains(cells, c => c.RowRole == RowKind.Total && Equals(c.SemanticValue, -13m));
        foreach (var cell in cells)
        {
            Assert.Equal((decimal)cell.SemanticValue! < 0 ? Color.Red : Color.Green, cell.Style.ForeColor);
        }
        var id = table.GetMeasureCells()[0].Content!.Id;
        var result = await paginator.TestConditionalFormatsAsync(request, id, rules);
        Assert.Equal(cells.Length, result.Records.Count);
        int last = result.Records.Count - 1;
        var total = await paginator.TestConditionalFormatsAsync(request, id, rules, last);
        Assert.Equal(0, total.WinningRules["Font.Italic"]);
        Assert.Equal(1, total.WinningRules["ForeColor"]);
        Assert.Equal(FontStyle.Bold | FontStyle.Italic, total.EffectiveStyle!.Font!.Style);
        Assert.Equal(Color.Red, total.EffectiveStyle.ForeColor);
    }

    [Fact]
    public async Task PaginateAsync_ConditionalShapeFill_PaintsOnlyTheShapeAndSupportsExplicitClear()
    {
        var report = ReportBuilder.Create("Shapes").Detail(b => b.Height(16)
            .Ellipse().Bounds(0, 0, 10, 10).Fill(Color.Blue)
            .ConditionalFormat("true", new Style(BackgroundColor: Color.Red))
            .Rectangle().Bounds(12, 0, 10, 10).Fill(Color.Blue)
            .ConditionalFormat("true", Style.Default.RestoreDefaults(StyleReset.BackgroundColor)))
            .Build();
        var primitives = Assert.Single((await report.PaginateAsync()).Pages).Primitives;
        Assert.Equal(Color.Red, Assert.Single(primitives.OfType<DrawEllipsePrimitive>()).Fill!.Color);
        Assert.Null(Assert.Single(primitives.OfType<DrawRectanglePrimitive>()).Fill);
    }

    [Fact]
    public void Validate_MissingFieldsOutsideMatrix_RejectsOnlyEnabledRules()
    {
        var report = ReportBuilder.Create("Scopes").DataSource("Sales", new[] { new { Amount = 1m } })
            .DetailDataSet("Sales")
            .Detail(b => b.Height(10)
                .Band.ConditionalFormat("Fields.Value < 0", new Style(BackgroundColor: Color.Red))
                .Text("Fields.Amount").Bounds(0, 0, 40, 8)
                .ConditionalFormat("Fields.Missing < 0", new Style(ForeColor: Color.Red), enabled: false))
            .Build();
        var validator = new LayoutExpressionValidator(report.Definition, new Dictionary<string, object?>(), new ExpressionCompiler());
        Assert.Equal("Detail.ConditionalFormats[0].Condition", Assert.Single(validator.Validate()).Property);
    }
}
