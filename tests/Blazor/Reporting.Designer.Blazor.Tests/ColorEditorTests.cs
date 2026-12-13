using Bunit;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Features.Workspace;
using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ColorEditorTests : BunitContext
{
    [Fact]
    public async Task RememberAsync_RepeatedAndTranslucentColors_RespectsConfiguredLimit()
    {
        var preferences = new WorkspacePreferences();
        var resources = new DesignerResources([], () => preferences, value =>
        {
            preferences = value;
            return Task.CompletedTask;
        })
        {
            ColorOptions = new DesignerColorOptions { RecentLimit = 2 }
        };
        var translucent = Color.Red with { A = 128 };
        await resources.RememberAsync(Color.Blue);
        await resources.RememberAsync(Color.Red);
        await resources.RememberAsync(translucent);
        await resources.RememberAsync(Color.Red);
        Assert.Equal(new[] { Color.Red, translucent }, preferences.RecentColors);
        resources.ColorOptions.RecentLimit = 0;
        await resources.RememberAsync(Color.Green);
        Assert.Empty(preferences.RecentColors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(254)]
    [InlineData(255)]
    public void Commit_AlphaByte_RoundTripsAndUsesCssChannelOrder(int alpha)
    {
        var color = new Color(255, 0, 0, (byte)alpha);
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Colors"));
        var item = new ElementViewModel(DesignerElementKind.Label, "total");
        state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(item);
        var editor = Render<ColorPicker>(p => p.Add(x => x.Label, "Color")
            .Add(x => x.ValueChanged, (Color? c) => { item.BackgroundColor = c; }));
        editor.Find(".ink-value").Change(color.ToHex());
        Assert.Equal(color, item.BackgroundColor);
        Assert.Equal(alpha == 255 ? "#FF0000" : $"#FF0000{alpha:X2}", ColorCssConverter.Css(color));
        foreach (var json in new[] { true, false })
        {
            var reopened = new DesignerState();
            if (json) reopened.LoadRepJson(state.SaveRepJson());
            else reopened.Load(state.Save());
            Assert.Equal(color, Assert.Single(reopened.Report.AllElements()).BackgroundColor);
        }
    }

    [Fact]
    public async Task ChangeFill_MultipleSelections_UndoesAtomicallyAndRespectsExpressions()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Colors"));
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var first = new ElementViewModel(DesignerElementKind.Label, "a") { BackgroundColor = Color.Red };
        var second = new ElementViewModel(DesignerElementKind.Label, "b");
        band.AddElement(first);
        band.AddElement(second);
        state.SelectMany([first, second]);
        var view = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));
        const string selector = ".context-tools [data-target=background] .ink-value";
        view.Find(selector).Change("#8000FF00|#FFFFFF|LeftRight");
        Assert.Equal(BackgroundGradientType.LeftRight, first.BackgroundGradient);
        view.Find(selector).Change("#8000FF00|#FFFFFF|Reflected|37");
        Assert.Equal(37, first.BackgroundGradientAngle);
        Assert.Equal(BackgroundGradientType.Reflected, second.BackgroundGradient);
        await view.InvokeAsync(() => state.History.Undo());
        Assert.Equal(0, first.BackgroundGradientAngle);
        Assert.Equal(BackgroundGradientType.LeftRight, second.BackgroundGradient);
        Assert.Equal(Color.White, second.BackgroundGradientEndColor);
        Assert.Contains(Color.FromHex("#8000FF00"), ReportColorCollector.Collect(state.Report));
        await view.InvokeAsync(() => state.History.Undo());
        Assert.Equal(Color.Red, first.BackgroundColor);
        Assert.Null(second.BackgroundColor);
        await view.InvokeAsync(() => state.History.Redo());
        Assert.Equal(first.BackgroundColor, second.BackgroundColor);
        await view.InvokeAsync(() => second.SetPropertyExpression("Style.BackgroundColor", "Fields.Color"));
        view.Find(selector).Change("#000000");
        Assert.Equal(Color.FromHex("#8000FF00"), first.BackgroundColor);
        Assert.Equal("Fields.Color", second.GetPropertyExpression("Style.BackgroundColor"));
    }

    [Fact]
    public void AddPalette_NamedTranslucentColor_PreservesAlphaAndRejectsDuplicateNames()
    {
        var options = new DesignerColorOptions().AddPalette("Corporate", p => p.Add("Primary", "#80010203"));
        var palette = Assert.Single(options.Palettes);
        Assert.Equal(new Color(1, 2, 3, 128), palette.Colors["Primary"]);
        Assert.Throws<ArgumentException>(() => palette.Add("primary", "#FF0000"));
    }
}
