using Bunit;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class FontEditorTests : BunitContext
{
    [Theory]
    [InlineData("10,25", 10.25)]
    [InlineData("8.5", 8.5)]
    [InlineData("", 12)]
    [InlineData("0", 12)]
    [InlineData("1000", 12)]
    [InlineData("NaN", 12)]
    public void ChangeSize_ManualInput_AcceptsOnlyValidPoints(string input, double expected)
    {
        var size = 12d;
        var picker = Render<FontPicker>(p => p.Add(x => x.Size, size)
            .Add(x => x.SizeChanged, (double n) => { size = n; }));
        picker.Find("input.size").Change(input);
        Assert.Equal(expected, size);
    }

    [Fact]
    public async Task ChangeFont_MultipleElements_UndoesOneActionAndHonorsExpressions()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var first = new ElementViewModel(DesignerElementKind.Label, "a") { FontFamily = "Arial" };
        var second = new ElementViewModel(DesignerElementKind.Label, "b") { FontFamily = "Tahoma" };
        band.AddElement(first);
        band.AddElement(second);
        state.SelectMany([first, second]);
        var view = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        const string selector = ".context-tools .font-family-picker input[type=hidden]";
        view.Find(selector).Change("Georgia");
        Assert.Equal("Georgia", first.FontFamily);
        Assert.Equal("Georgia", second.FontFamily);
        await view.InvokeAsync(() => state.History.Undo());
        Assert.Equal("Arial", first.FontFamily);
        Assert.Equal("Tahoma", second.FontFamily);
        await view.InvokeAsync(() => second.SetPropertyExpression("Style.Font.Family", "'Tahoma'"));
        view.Find(selector).Change("Verdana");
        Assert.Equal("Arial", first.FontFamily);
        Assert.Equal("Tahoma", second.FontFamily);
    }
}
