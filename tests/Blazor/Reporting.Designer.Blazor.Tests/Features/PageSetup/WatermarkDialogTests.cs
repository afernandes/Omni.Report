using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class WatermarkDialogTests : BunitContext
{
    [Fact]
    public void Apply_EditedWatermark_CommitsOnlyWhenConfirmed()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var initial = PageSetup.A4Portrait with { Watermark = new PageWatermark { Text = new WatermarkText("Original") } };
        PageSetup? committed = null;
        var dialog = Render<PageSetupDialog>(p => p.Add(c => c.Visible, true).Add(c => c.InitialPageSetup, initial)
            .Add(c => c.OnApplied, page => committed = page));
        AngleSharp.Dom.IElement Tab(string name) => dialog.Find($"[role=tab][id$='-{name}-tab']");
        Assert.Equal(2, dialog.FindAll("[role=tablist] [role=tab]").Count);
        var topMargin = dialog.Find("input[title=Top]");
        topMargin.Change("12.5");
        Assert.Equal("true", Tab("paper").GetAttribute("aria-selected"));
        Tab("watermark").Click();
        Assert.Equal("true", Tab("watermark").GetAttribute("aria-selected"));
        Assert.Equal(Tab("watermark").Id, dialog.Find("[role=tabpanel]:not([hidden])").GetAttribute("aria-labelledby"));
        dialog.Find("fieldset input[type=text]").Change("Approved");
        Tab("paper").Click();
        Assert.Equal("-1", Tab("watermark").GetAttribute("tabindex"));
        Tab("watermark").Click();
        Assert.Equal("Approved", dialog.Find("fieldset input[type=text]").GetAttribute("value"));
        Assert.Null(committed);
        Assert.Equal("Original", initial.Watermark.Text!.Value);
        dialog.FindAll("button").Single(b => b.TextContent == "Apply").Click();
        Assert.Equal("Approved", committed!.Watermark!.Text!.Value);
        Assert.Equal(Reporting.Geometry.Unit.FromMm(12.5), committed.Margins.Top);
    }
}
