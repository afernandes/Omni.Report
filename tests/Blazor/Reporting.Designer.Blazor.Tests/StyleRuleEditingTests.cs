using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Localization;
using Reporting.CodeFirst;
using Reporting.DataSources;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class StyleRuleEditingTests : BunitContext
{
    [Fact]
    public void ToElement_EditBold_PreservesOtherAttributes()
    {
        var style = new Style(Font: new Font("Inter", 18, FontStyle.Italic | FontStyle.Underline),
            Format: "C2", Border: Border.None, BasedOn: "Warning");
        var vm = ElementViewModel.FromElement(new TextBoxElement
        {
            Expression = "42",
            ConditionalFormats = new([new ConditionalFormat("true", style)])
        });
        vm.ConditionalFormats[0].Bold = true;
        Assert.Equal(style with { Font = style.Font!.AddStyle(FontStyle.Bold) },
            vm.ToElement().ConditionalFormats[0].Style);
    }

    [Fact]
    public async Task Build_CodeFirstThroughDesigner_PreservesSparseDeclarationsAndRenderedValues()
    {
        var border = Border.Uniform(BorderLineStyle.Solid, 1.Mm(), Color.Red);
        var definition = ReportBuilder.Create("Styles")
            .NamedStyle("Body", s => s with
            {
                Font = new Font("Inter", 18),
                BackgroundColor = Color.Red,
                Border = border,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                WordWrap = false
            })
            .NamedStyle("Warning", s => s with { ForeColor = Color.Red })
            .Detail(d => d.Height(8).Text("42").At(0, 0).Size(50, 6).BasedOn("Body")
                .AlignLeft().AlignTop().WordWrap().Bold().Border(Border.None, BorderEdges.Top)
                .ResetStyle(StyleReset.BackgroundColor)
                .ConditionalFormat("1 = 1", new Style(BasedOn: "Warning"))
                .ConditionalFormat("2 > 1", Style.Default.WithFontStyle(FontStyle.Italic), stopIfTrue: true)
                .ConditionalFormat("true", new Style(ForeColor: Color.Black), enabled: false))
            .Build().Definition;
        var original = definition.Detail.Elements[0];
        var edited = ReportDefinitionViewModel.FromDefinition(definition).Build();
        IReportSerializer[] serializers = [new OmniJsonSerializer(), new OmniPackageSerializer(),
            new RepxSerializer(), new RepJsonSerializer()];
        foreach (var serializer in serializers)
        {
            var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(edited));
            var item = reopened.Detail.Elements[0];
            Assert.Equal(original.Style, item.Style);
            Assert.Equal(original.ConditionalFormats, item.ConditionalFormats);
            Assert.Equal(definition.NamedStyles, reopened.NamedStyles);
            var report = await new ReportPaginator().PaginateAsync(new PaginationRequest
            {
                Definition = reopened,
                DataSources = new DataSourceRegistry()
            });
            var result = Assert.Single(report.Pages[0].Primitives.OfType<DrawTextPrimitive>()).Style;
            Assert.Equal(new Font("Inter", 18, FontStyle.Bold | FontStyle.Italic), result.Font);
            var resolved = new NamedStyleResolver(reopened.NamedStyles).Resolve(item.Style);
            Assert.Equal(border with { Top = BorderSide.None }, resolved.Border);
            Assert.Equal(HorizontalAlignment.Left, result.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Top, result.VerticalAlignment);
            Assert.True(result.WordWrap);
            Assert.Null(resolved.BackgroundColor);
            Assert.Equal(Color.Red, result.ForeColor);
        }
    }

    [Fact]
    public void Apply_DefaultThenInherit_RestoresLocalValueThroughUndo()
    {
        Services.AddOmniReportLocalization();
        var item = ElementViewModel.FromElement(new TextBoxElement
        {
            Expression = "42",
            Style = new Style(BasedOn: "Body", BackgroundColor: Color.Red)
        });
        var history = new CommandHistory();
        var editor = Render<StyleOverrides>(p => p.Add(x => x.Element, item).Add(x => x.EditHistory, history));
        editor.Find("select").Change("BackgroundColor");
        editor.FindAll("button")[1].Click();
        Assert.Null(item.LocalStyle.BackgroundColor);
        Assert.Equal(StyleReset.BackgroundColor, item.LocalStyle.Reset);
        editor.FindAll("button")[0].Click();
        Assert.Equal(new Style(BasedOn: "Body"), item.LocalStyle);
        history.Undo();
        Assert.Equal(StyleReset.BackgroundColor, item.LocalStyle.Reset);
        history.Undo();
        Assert.Equal(Color.Red, item.LocalStyle.BackgroundColor);
    }

    [Fact]
    public void Apply_ReorderedDraft_CommitsOneUndoableChange()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddOmniReportLocalization();
        var item = ElementViewModel.FromElement(new TextBoxElement
        {
            Expression = "42",
            ConditionalFormats = new([new ConditionalFormat("true", new Style(ForeColor: Color.Red))])
        });
        var history = new CommandHistory();
        var editor = Render<ConditionalRulesDialog>(p => p.Add(x => x.Element, item)
            .Add(x => x.Report, new ReportDefinitionViewModel("Draft"))
            .Add(x => x.Validate, _ => null)
            .Add(x => x.Test, (_, _, _) => throw new InvalidOperationException())
            .Add(x => x.History, history));
        editor.FindAll(".rules .tools button")[1].Click();
        editor.Find(".condition input").Input("2 > 1");
        editor.FindAll(".rules input[type=checkbox]")[1].Change(true);
        editor.FindAll(".rules .tools button")[2].Click();
        Assert.Single(item.ConditionalFormats);
        editor.Find(".dlg-foot .primary").Click();
        Assert.Equal(2, item.ConditionalFormats.Count);
        Assert.Equal("2 > 1", item.ConditionalFormats[0].Condition);
        Assert.True(item.ConditionalFormats[0].StopIfTrue);
        Assert.True(history.Undo());
        Assert.Equal("true", Assert.Single(item.ConditionalFormats).Condition);
        Assert.False(history.CanUndo);
        Assert.True(history.Redo());
        Assert.Equal(2, item.ConditionalFormats.Count);
    }

    [Fact]
    public async Task Test_DesignerSelection_ResolvesRowRulesAndDiscardsPreviewOnEdit()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var report = ReportBuilder.Create("Payments")
            .DataSource("Items", new[] { new { Amount = -1m }, new { Amount = 2m } })
            .DetailDataSet("Items")
            .Detail(d => d.Height(8).Text("Fields.Amount").Bounds(0, 0, 50, 6)
                .ConditionalFormat("Fields.Amount < 0", new Style(ForeColor: Color.Red)))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        state.PreviewDataRegistry = report.DataSources;
        var item = state.Report.AllElements().Single();
        state.SelectMany([item]);
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        await designer.Find(".edit-rules").ClickAsync(new());
        await designer.Find(".test button").ClickAsync(new());
        Assert.Single(designer.FindAll(".winners button"));
        Assert.Equal(2, designer.FindAll(".comparison .sample").Count);
        await designer.Find(".winners button").ClickAsync(new());
        await designer.Find(".test select").ChangeAsync("1");
        Assert.Empty(designer.FindAll(".winners button"));
        await designer.Find(".condition input").InputAsync(new() { Value = "Fields.Amount > 0" });
        Assert.Empty(designer.FindAll(".test .comparison"));
        await designer.Find(".rules button[aria-label=Remove]").ClickAsync(new());
        Assert.Empty(designer.FindAll(".rule-list .rule"));
        await designer.Find(".dlg-foot .btn").ClickAsync(new());
        Assert.Equal("Fields.Amount < 0", Assert.Single(item.ConditionalFormats).Condition);
    }

    [Fact]
    public void OpenRules_DesignerSelection_CancelDiscardsDraft()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Conditions"));
        var item = new ElementViewModel(DesignerElementKind.Label, "amount");
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(item);
        state.SelectMany([item]);
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        designer.Find(".edit-rules").Click();
        designer.Find(".rules .add").Click();
        designer.Find(".condition input").Input("1 > 2");
        designer.Find(".dlg-foot .btn").Click();
        Assert.Empty(designer.FindAll(".rules"));
        Assert.Empty(item.ConditionalFormats);
        Assert.False(state.History.CanUndo);
    }

    [Fact]
    public void Apply_BandComparison_PreservesDefinitionAndHistory()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddOmniReportLocalization();
        var original = ReportBuilder.Create("Band")
            .Detail(b => b.Height(6).Band.ConditionalFormat("true", new Style(BackgroundColor: Color.Red)))
            .Build().Definition;
        var report = ReportDefinitionViewModel.FromDefinition(original);
        var band = report.FindBand(DesignerBandKind.Detail)!;
        var history = new CommandHistory();
        var editor = Render<ConditionalRulesDialog>(p => p.Add(x => x.Band, band)
            .Add(x => x.Report, report).Add(x => x.Operands, new[] { "RowNumber() % 2" })
            .Add(x => x.Validate, _ => null)
            .Add(x => x.Test, (_, _, _) => throw new InvalidOperationException())
            .Add(x => x.History, history));
        editor.Find(".inputs button").Click();
        editor.Find(".dlg-foot .primary").Click();
        var saved = Assert.Single(report.Build().Detail.ConditionalFormats);
        Assert.Equal("RowNumber() % 2 = 0", saved.Condition);
        Assert.Equal(Color.Red, saved.Style.BackgroundColor);
        Assert.True(history.Undo());
        Assert.Equal(original.Detail.ConditionalFormats, report.Build().Detail.ConditionalFormats);
        Assert.True(history.Redo());
        Assert.Equal(saved, Assert.Single(report.Build().Detail.ConditionalFormats));
    }
}
