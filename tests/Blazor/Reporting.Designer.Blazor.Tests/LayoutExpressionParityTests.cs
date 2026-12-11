using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Metadata;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class LayoutExpressionParityTests : BunitContext
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PaginateAsync_DesignerAndCodeFirstCycle_ReturnsIdenticalDiagnosticBeforeReadingRows(bool json)
    {
        bool read = false;
        IEnumerable<int> Items()
        {
            read = true;
            yield return 1;
        }

        const string formula = "Variables.FirstHeight";
        var report = ReportBuilder.Create("Orders")
            .DataSource("Items", Items())
            .Variable("FirstHeight", "Variables.SecondHeight", Reporting.Parameters.VariableScope.Row)
            .Variable("SecondHeight", "Variables.FirstHeight", Reporting.Parameters.VariableScope.Row)
            .DetailDataSet("Items")
            .Detail(b => b.Height(8).Height(formula))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var band = state.Report.Bands.Single(b => b.Kind == DesignerBandKind.Detail);
        band.SetExpression("Height", null);
        band.SetExpression("Height", formula);
        IReportSerializer format = json ? new RepJsonSerializer() : new RepxSerializer();
        var reopened = format.LoadFromBytes(format.SaveToBytes(state.BuildDefinition()));

        var first = await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => report.PaginateAsync());
        var second = await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => new ReportPaginator().PaginateAsync(
            new PaginationRequest { Definition = reopened, DataSources = report.DataSources }));
        Assert.Equal(first.Message, second.Message);
        Assert.Contains("Detail.Height (Layout)", first.Message);
        Assert.Contains("Variables.FirstHeight -> Variables.SecondHeight -> Variables.FirstHeight", first.Message);
        Assert.False(read);
    }

    [Fact]
    public async Task PaginateAsync_DrawingBindingWithFinalPageCount_PaintsTheFinalPass()
    {
        var report = ReportBuilder.Create("Orders")
            .Page(p => p.CustomPaper("Small", 80, 60).Margins(5))
            .DataSource("Items", new[] { new { Number = 1 }, new { Number = 2 } })
            .DetailDataSet("Items")
            .Detail(b => b.Height("30").Band.BackgroundColor("IIF(Page.Total = 2, '#0000FF', '#FFFFFF')")
                .Text("{Fields.Number}").Bounds(0, 0, 20, 5))
            .Build();
        var pages = (await report.PaginateAsync()).Pages;
        Assert.Equal(2, pages.Count);
        Assert.All(pages, page => Assert.Equal(Color.Blue,
            Assert.Single(page.Primitives.OfType<DrawRectanglePrimitive>(), fill => fill.IsBackground).Fill!.Color));
    }

    [Fact]
    public void Apply_InvalidLayoutDraft_ShowsDiagnosticAndKeepsOriginalBinding()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var validator = new LayoutExpressionValidator(ReportDefinition.Empty("Test"), new Dictionary<string, object?>(), new ExpressionCompiler());
        string? applied = null;
        var dialog = Render<ExpressionEditorDialog>(p => p.Add(x => x.Visible, true).Add(x => x.IsFormula, true)
            .Add(x => x.InitialExpression, "Page.Total")
            .Add(x => x.ValidateBinding, draft => validator.Validate("Detail.Height", draft, ReportEvaluationPhase.Layout)?.Format())
            .Add(x => x.OnApplied, value => applied = value));
        dialog.FindAll("button").Single(b => b.TextContent == "Apply").Click();
        Assert.Contains("Detail.Height (Layout): unavailable reference: Detail.Height -&gt; Page.Total.", dialog.Markup);
        Assert.Null(applied);
    }
}
