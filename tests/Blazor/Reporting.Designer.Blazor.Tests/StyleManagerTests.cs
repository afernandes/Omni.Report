using Bunit;
using Reporting.Designer.Blazor.Components;
using FluentAssertions;
using Reporting.Bands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public class StyleManagerTests : BunitContext
{
    [Fact]
    public void Apply_NewDerivedStyle_EditsPartialAppearanceAndRestoresInOneStep()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.Report.SetNamedStyle("Base", new Style(ForeColor: Color.Red));
        var editor = Render<StyleManagerDialog>(p => p.Add(x => x.State, state));
        editor.Find(".manager .add").Click();
        editor.Find(".prompt input").Input("Base");
        editor.Find(".prompt .primary").Click();
        Assert.Contains("unique", editor.Find("[role=alert]").TextContent);
        editor.Find(".prompt input").Input("Price");
        editor.Find(".prompt .primary").Click();
        editor.Find(".appearance > label select").Change("Base");
        editor.Find(".flags select").Change("on");
        editor.FindAll(".flags select")[1].Change("off");
        editor.FindAll(".flags select")[1].Change("");
        editor.Find(".fields input").Change("N2");
        editor.Find(".fields select").Change("False");
        editor.FindAll(".fields select")[1].Change("Right");
        editor.FindAll(".fields select")[2].Change("Bottom");
        Assert.Single(state.Report.NamedStyleNames);
        editor.Find(".dlg-foot .primary").Click();
        var style = state.Report.GetNamedStyle("Price");
        Assert.Equal("Base", style.BasedOn);
        Assert.Equal(FontParts.Bold, style.FontParts);
        Assert.Equal("N2", style.Format);
        Assert.False(style.WordWrap);
        Assert.Equal(HorizontalAlignment.Right, style.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Bottom, style.VerticalAlignment);
        Assert.True(state.History.Undo());
        Assert.Equal("Base", Assert.Single(state.Report.NamedStyleNames));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delete_RenamedReferencedStyle_PreservesOrReplacesAndLocates(bool replace)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.Report.SetNamedStyle("Base", new Style(ForeColor: Color.Red));
        var item = new ElementViewModel(DesignerElementKind.Label, "amount") { BasedOn = "Base" };
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(item);
        var editor = Render<StyleManagerDialog>(p => p.Add(x => x.State, state));
        void RenameOrCopy(int index, string name)
        {
            editor.FindAll("section .tools button")[index].Click();
            editor.Find(".prompt input").Input(name);
            editor.Find(".prompt .primary").Click();
        }
        RenameOrCopy(0, "Original");
        RenameOrCopy(1, "Copy");
        editor.FindAll(".entry").Single(button => button.TextContent.Contains("Original")).Click();
        editor.FindAll("section .tools button")[2].Click();
        if (replace)
        {
            editor.Find(".prompt select").Change("Copy");
        }
        editor.Find(".prompt .primary").Click();
        editor.Find(replace ? ".uses button" : ".dlg-foot .primary").Click();
        Assert.Equal("Copy", Assert.Single(state.Report.NamedStyleNames));
        Assert.Equal(replace ? "Copy" : null, item.BasedOn);
        Assert.Equal(Color.Red, state.Report.DesignColors(item).ForeColor);
        if (replace)
        {
            Assert.Same(item, state.SelectedElement);
        }
        Assert.True(state.History.Undo());
        Assert.Equal("Base", item.BasedOn);
    }

    [Fact]
    public void OpenManager_FromSelection_SearchesDraftAndDiscardsOnCancel()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Styles"));
        var item = new ElementViewModel(DesignerElementKind.Label, "amount");
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(item);
        state.SelectMany([item]);
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        designer.Find(".edit-styles").Click();
        designer.FindAll(".manager .add").Last().Click();
        designer.Find(".prompt input").Input("Amount");
        designer.Find(".prompt .primary").Click();
        designer.Find(".manager .panel-search input").Input("missing");
        Assert.Empty(designer.FindAll(".manager .entry"));
        designer.Find(".manager .panel-search input").Input("MOU");
        Assert.Single(designer.FindAll(".manager .entry"));
        designer.Find(".dlg-foot .btn").Click();
        Assert.Empty(state.Report.NamedStyleNames);
        Assert.False(state.History.CanUndo);
    }

    [Fact]
    public void StyleCommand_TablixRunReference_RemovesAndRestoresBase()
    {
        var run = new TextRun("Price", new Style(BasedOn: "Base"));
        var text = new TextBoxElement { Expression = "1", TextRuns = new([run]) };
        var table = new TablixElement { Cells = new([new TablixCell(0, 0, text)]) };
        var report = ReportDefinition.Empty("Sales") with { Detail = DetailBand.Empty with { Elements = new([table]) } };
        var vm = ReportDefinitionViewModel.FromDefinition(new ReportStyleEditor(report)
            .Set("Base", new Style { ForeColor = Color.Red }).Definition);

        Style RunStyle()
        {
            var matrix = Assert.IsType<TablixElement>(vm.Build().Detail.Elements.Single());
            return Assert.IsType<TextBoxElement>(matrix.Cells.Single().Content).TextRuns.Single().Style!;
        }

        var history = new CommandHistory();
        history.Push(vm.StyleCommand(new ReportStyleEditor(vm.Build()).Remove("Base").Definition));
        Assert.Null(RunStyle().BasedOn);
        Assert.Equal(Color.Red, RunStyle().ForeColor);
        history.Undo();
        Assert.Equal("Base", RunStyle().BasedOn);
    }

    [Fact]
    public void StyleCommand_CombinedEdits_RestoresStylesRulesAndSelectionInOneStep()
    {
        var style = new Style { BasedOn = "Base" };
        var rule = new ConditionalFormat("true", style);
        var text = new TextBoxElement { Expression = "1", Style = style, ConditionalFormats = new([rule]) };
        var box = new RectangleElement { Children = new([text]) };
        var report = ReportDefinition.Empty("Report") with
        {
            Detail = DetailBand.Empty with { Elements = new([box]), ConditionalFormats = new([rule]) }
        };
        var vm = ReportDefinitionViewModel.FromDefinition(new ReportStyleEditor(report)
            .Set("Base", new Style { Format = "N2" }).Definition);
        var element = vm.AllElements().Single(item => item.Id == text.Id);
        var history = new CommandHistory();
        var editor = new ReportStyleEditor(vm.Build()).Duplicate("Base", "Copy").Rename("Base", "Amount");
        history.Push(vm.StyleCommand(editor.Definition));

        element.LocalStyle.BasedOn.Should().Be("Amount");
        element.ConditionalFormats.Single().Declaration.BasedOn.Should().Be("Amount");
        vm.Build().Detail.ConditionalFormats.Single().Style.BasedOn.Should().Be("Amount");
        history.Undo();
        history.CanUndo.Should().BeFalse();
        element.LocalStyle.BasedOn.Should().Be("Base");
        vm.NamedStyleNames.Should().Equal("Base");
        vm.Build().Detail.ConditionalFormats.Single().Style.BasedOn.Should().Be("Base");
        history.Redo();
        vm.AllElements().Single(item => item.Id == text.Id).Should().BeSameAs(element);
        vm.NamedStyleNames.Should().BeEquivalentTo("Amount", "Copy");
        element.LocalStyle.BasedOn.Should().Be("Amount");
    }
}
