using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ColorMaintenanceTests
{
    [Fact]
    public void Calculate_AlphaLayers_CompositesFromPaperToText()
    {
        Assert.Equal(21, TextContrast.Calculate(Color.Black, Color.Transparent, Color.White), 6);
        Assert.Equal(1, TextContrast.Calculate(Color.Transparent, Color.White, Color.Black), 6);
        Assert.Equal(1, TextContrast.Calculate(Color.Black, Color.Transparent, Color.Black), 6);
        Assert.InRange(TextContrast.Calculate(Color.Black, Color.White with { A = 128 }, Color.Black), 5.31, 5.32);
    }

    [Fact]
    public void Evaluate_InheritedBackgroundAndLargeText_UsesEffectiveColorsAndSkipsDynamicPaint()
    {
        var report = new ReportDefinitionViewModel("Test");
        var band = report.FindBand(DesignerBandKind.Detail)!;
        report.SetNamedStyle("Heading", new Style(BackgroundColor: Color.White));
        var item = new ElementViewModel(DesignerElementKind.Label, "title")
        {
            BasedOn = "Heading",
            ForeColor = Color.Gray,
            FontSize = 12
        };
        band.AddElement(item);
        Assert.True(TextContrast.Evaluate(report, band, item)?.Low);
        item.FontSize = 18;
        Assert.False(TextContrast.Evaluate(report, band, item)?.Low);
        item.SetPropertyExpression("Style.ForeColor", "Fields.Ink");
        Assert.Null(TextContrast.Evaluate(report, band, item));
    }

    [Fact]
    public void Plan_MixedTargets_RespectsBindingsLocksAlphaAndSingleUndo()
    {
        var report = new ReportDefinitionViewModel("Test");
        var band = report.FindBand(DesignerBandKind.Detail)!;
        band.BackgroundColor = Color.Red;
        report.SetNamedStyle("Heading", new Style(BackgroundColor: Color.Red));
        var item = new ElementViewModel(DesignerElementKind.Label, "title")
        {
            ForeColor = Color.Red,
            BackgroundColor = Color.Red with { A = 128 },
            Border = Border.Uniform(BorderLineStyle.Solid, Unit.FromPoint(1), Color.Red)
        };
        item.SetPropertyExpression("Style.Border.Top.Color", "Fields.Ink");
        var locked = new ElementViewModel(DesignerElementKind.Label, "locked") { ForeColor = Color.Red, IsLocked = true };
        band.AddElement(item);
        band.AddElement(locked);
        var scopes = new HashSet<ColorScope> { ColorScope.Text, ColorScope.Borders, ColorScope.Bands, ColorScope.Backgrounds };
        var plan = ColorReplacement.Plan(report, Color.Red, Color.Blue, scopes);
        Assert.Equal(5, plan.Count);
        Assert.Equal(3, plan.CountFor(ColorScope.Borders));
        Assert.Equal(Color.Red, item.ForeColor);
        var history = new CommandHistory();
        plan.Apply(history);
        Assert.Equal(Color.Blue, item.ForeColor);
        Assert.Equal(Color.Red, locked.ForeColor);
        Assert.Equal(Color.Red, item.Border!.Top.Color);
        Assert.Equal(Color.Blue, item.Border.Bottom.Color);
        Assert.Equal(Color.Red with { A = 128 }, item.BackgroundColor);
        Assert.Equal(Color.Red, report.GetNamedStyle("Heading").BackgroundColor);
        Assert.Equal(Color.Blue, band.BackgroundColor);
        history.Undo();
        Assert.False(history.CanUndo);
        Assert.Equal(Color.Red, item.Border.Bottom.Color);
        Assert.Equal(Color.Red, band.BackgroundColor);
        history.Redo();
        Assert.Equal("Fields.Ink", item.GetPropertyExpression("Style.Border.Top.Color"));
        Assert.Equal(Color.Blue, item.Border.Bottom.Color);
    }

    [Fact]
    public void Plan_SharedStyle_CountsOnlyStoredColors()
    {
        var report = new ReportDefinitionViewModel("Test");
        report.SetNamedStyle("Heading", new Style(BackgroundColor: Color.Red, ForeColor: Color.Red));
        var scopes = new HashSet<ColorScope> { ColorScope.Styles };
        Assert.Equal(0, ColorReplacement.Plan(report, Color.Red, Color.Red, scopes).Count);
        var plan = ColorReplacement.Plan(report, Color.Red, Color.Green, scopes);
        Assert.Equal(2, plan.Count);
        var history = new CommandHistory();
        plan.Apply(history);
        Assert.Equal(Color.Green, report.GetNamedStyle("Heading").ForeColor);
        history.Undo();
        Assert.Equal(Color.Red, report.GetNamedStyle("Heading").BackgroundColor);
    }
}
