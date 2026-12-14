using Bunit;
using FluentAssertions;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// The double-click inline editor must render INSIDE the element it edits, so it inherits the element's
/// exact on-screen box (band offset, gutters, zoom already applied to the .el). It used to be positioned
/// at the .page level with recomputed mm coordinates that drifted far out of place.
/// </summary>
public class InlineEditorPositionTests : BunitContext
{
    public InlineEditorPositionTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void DoubleClick_TextBox_AnchorsEditorInsideElement()
    {
        var vm = new ReportDefinitionViewModel("edit");
        foreach (var b in vm.Bands.ToList()) vm.RemoveBand(b);
        vm.AddBand(new BandViewModel(DesignerBandKind.Detail, Unit.FromMm(20)));
        vm.Bands.Single().AddElement(new ElementViewModel(DesignerElementKind.TextBox, "t1")
        {
            Expression = "{Fields.X}",
            X = Unit.FromMm(30), Y = Unit.FromMm(5), Width = Unit.FromMm(40), Height = Unit.FromMm(8),
        });

        var cut = Render<BandCanvas>(p => p.Add(c => c.Report, vm));
        cut.Find(".el").DoubleClick();

        // The editor must be a DESCENDANT of the element (so it overlays it exactly) and fill it.
        cut.Find(".el > .inline-frame > .inline-editor").Should().NotBeNull();
        cut.FindAll(".inline-editor").Count.Should().Be(1, "exactly one inline editor, on the edited element");
    }

    [Theory]
    [InlineData(DesignerElementKind.TextBox)]
    [InlineData(DesignerElementKind.Label)]
    public void Edit_EnterAndEscape_RecordsOnlyConfirmedChanges(DesignerElementKind kind)
    {
        var report = new ReportDefinitionViewModel("Test");
        var item = new ElementViewModel(kind, "item") { Text = "Before", Expression = "Before" };
        report.Bands.First().AddElement(item);
        var history = new CommandHistory();
        var cut = Render<BandCanvas>(p => p.Add(c => c.Report, report).AddCascadingValue(history));
        string Read() => kind == DesignerElementKind.Label ? item.Text : item.Expression;

        cut.Find(".el").DoubleClick();
        cut.Find(".inline-editor").Input("Changed");
        cut.Find(".inline-editor").KeyDown("Enter");
        Assert.Equal("Changed", Read());
        history.Undo();
        Assert.Equal("Before", Read());
        history.Redo();
        Assert.Equal("Changed", Read());

        cut.Find(".el").DoubleClick();
        cut.Find(".inline-editor").Input("Discarded");
        cut.Find(".inline-editor").KeyDown("Escape");
        Assert.Equal("Changed", Read());
        history.Undo();
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void OpenExpression_UnsavedInput_ForwardsDraftWithoutChangingReport()
    {
        var report = new ReportDefinitionViewModel("Test");
        var item = new ElementViewModel(DesignerElementKind.TextBox, "item") { Expression = "Before" };
        report.Bands.First().AddElement(item);
        string? draft = null;
        var cut = Render<BandCanvas>(p => p.Add(c => c.Report, report)
            .Add(c => c.EditExpression, value => { draft = value; }));
        cut.Find(".el").DoubleClick();
        cut.Find(".inline-editor").Input("{Fields.Name}");
        cut.Find(".inline-fx").Click();
        Assert.Equal("{Fields.Name}", draft);
        Assert.Equal("Before", item.Expression);
        Assert.Empty(cut.FindAll(".inline-editor"));
    }
}
