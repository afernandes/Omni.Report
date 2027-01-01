using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PageSetupDialogTests : BunitContext
{
    public PageSetupDialogTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Apply_ExistingPageForm_PreservesArtworkAndDestinations()
    {
        var form = new PageForm(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII="))
        { Destinations = PageFormDestination.Digital };
        PageSetup? applied = null;
        var cut = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.InitialPageSetup, PageSetup.A4Portrait with { Form = form })
            .Add(c => c.OnApplied, value => applied = value));
        cut.Find("input[value=Landscape]").Change(true);
        cut.Find(".dlg-foot .primary").Click();
        Assert.Equal(form, applied!.Form);
        Assert.Equal(Orientation.Landscape, applied.Orientation);
    }

    [Fact]
    public void Apply_LabelStock_ValidatesAndCommitsPhysicalDimensions()
    {
        PageSetup? applied = null;
        var cut = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.OnApplied, value => applied = value));
        cut.Find(".label-toggle input").Change(true);
        cut.FindAll(".label-fields input")[0].Change("0");
        Assert.True(cut.Find(".dlg-foot .primary").HasAttribute("disabled"));
        cut.FindAll(".label-fields input")[0].Change("42");
        cut.FindAll(".label-fields input")[1].Change("3");
        cut.Find(".dlg-foot .primary").Click();
        Assert.Equal(new LabelLayout(42.Mm(), 3.Mm()), applied!.Labels);
    }

    [Fact]
    public void Apply_LandscapeWithTwoColumns_PreservesPaperMarginsAndGap()
    {
        var paper = new PaperSize("Label stock", Unit.FromMm(90), Unit.FromMm(120));
        PageSetup? applied = null;
        var cut = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.InitialPageSetup, new PageSetup(paper, Margins: Thickness.Uniform(Unit.FromMm(20))))
            .Add(c => c.OnApplied, value => applied = value));

        Assert.Equal("20", cut.Find("input[title=Top]").GetAttribute("value"));
        Assert.True(cut.Find(".column-fields input[step=any]").HasAttribute("disabled"));
        cut.Find("input[value=Landscape]").Change(true);
        cut.Find(".column-fields input[step='1']").Change("2");
        cut.Find(".column-fields input[step=any]").Change("5");
        cut.Find("input[title=Right]").Change("7");
        Assert.Null(applied);
        cut.Find(".dlg-foot .primary").Click();

        Assert.NotNull(applied);
        Assert.Equal(paper, applied.Paper);
        Assert.Equal(paper.Height, applied.PageWidth);
        Assert.Equal(paper.Width, applied.PageHeight);
        Assert.Equal(Unit.FromMm(7), applied.Margins.Right);
        Assert.Equal(Unit.FromMm(20), applied.Margins.Bottom);
        Assert.Equal(2, applied.Columns);
        Assert.Equal(Unit.FromMm(5), applied.ColumnSpacing);
    }

    [Fact]
    public void Apply_ContinuousPaper_UsesPortraitAndSingleColumn()
    {
        PageSetup? applied = null;
        var cut = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.InitialPageSetup, new PageSetup(PaperSize.A5, Orientation.Landscape, Columns: 2))
            .Add(c => c.OnApplied, value => applied = value));

        cut.Find("select").Change("Thermal80");
        Assert.True(cut.Find("input[value=Portrait]").HasAttribute("checked"));
        Assert.True(cut.Find("input[value=Landscape]").HasAttribute("disabled"));
        Assert.All(cut.FindAll(".column-fields input"), input => Assert.True(input.HasAttribute("disabled")));
        cut.Find("select").Change("A4");
        Assert.True(cut.Find("input[value=Landscape]").HasAttribute("checked"));
        Assert.Equal("2", cut.Find(".column-fields input").GetAttribute("value"));
        cut.Find("select").Change("Thermal80");
        cut.Find(".dlg-foot .primary").Click();

        Assert.NotNull(applied);
        Assert.Equal(PaperSize.Thermal80.Width, applied.PageWidth);
        Assert.True(applied.IsContinuous);
        Assert.Equal(1, applied.Columns);
    }

    [Fact]
    public void Apply_InvalidPageGeometry_BlocksUntilCorrected()
    {
        var cut = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true)
            .Add(c => c.PageFooterHeight, Unit.FromMm(10)));
        cut.Find("input[title=Bottom]").Change("270");
        Assert.True(cut.Find(".dlg-foot .primary").HasAttribute("disabled"));
        cut.Find("input[title=Bottom]").Change("20");
        cut.Find(".column-fields input[step='1']").Change("2");
        cut.Find(".column-fields input[step=any]").Change("200");
        Assert.Contains("gap", cut.Find("[role=alert]").TextContent);
        cut.Find(".column-fields input[step=any]").Change("5");
        Assert.False(cut.Find(".dlg-foot .primary").HasAttribute("disabled"));
    }
}
