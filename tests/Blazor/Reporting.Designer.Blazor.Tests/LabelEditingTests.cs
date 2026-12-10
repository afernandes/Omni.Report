using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class LabelEditingTests : BunitContext
{
    public LabelEditingTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public async Task Edit_LabelDetail_ConfinesGesturesKeyboardClipboardAndPropertyChanges()
    {
        var state = new DesignerState();
        var stock = new LabelLayout(42.Mm(), 3.Mm());
        state.Report.PageSetup = new PageSetup(PaperSize.A4, Margins: Thickness.Uniform(12.5.Mm()),
            Columns: 2, ColumnSpacing: 5.Mm()) { Labels = stock };
        var width = state.Report.PageSetup.GetColumnWidth();
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var field = new ElementViewModel(DesignerElementKind.Label, "number")
        {
            Bounds = new Rectangle(0.Mm(), 0.Mm(), 20.Mm(), 5.Mm())
        };
        band.Elements.Add(field);
        var designer = Render<ReportDesigner>(p => p.Add(c => c.InitialState, state));
        await designer.InvokeAsync(() => state.SelectedElement = field);

        await designer.InvokeAsync(() => designer.Instance.OnToolboxDrop(new()
        {
            Kind = "Label", BandKind = "Detail", XMm = 95, YMm = 1
        }));
        await designer.InvokeAsync(() => designer.Instance.OnFieldDrop(new()
        {
            FieldName = "Id", BandKind = "Detail", XMm = 5, YMm = 43
        }));
        Assert.Single(band.Elements);
        await designer.InvokeAsync(() => designer.Instance.OnGestureCommit(new()
        {
            Kind = "move", ElementId = field.Id, BandKind = "Detail", XMm = 130, YMm = 52
        }));
        Assert.Equal(width, field.Bounds.Right);
        Assert.Equal(stock.Height, field.Bounds.Bottom);

        var root = designer.Find(".report-designer");
        await root.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight" });
        await root.KeyDownAsync(new KeyboardEventArgs { Key = "d", CtrlKey = true });
        await root.KeyDownAsync(new KeyboardEventArgs { Key = "c", CtrlKey = true });
        await root.KeyDownAsync(new KeyboardEventArgs { Key = "v", CtrlKey = true });
        Assert.Equal(3, band.Elements.Count);
        Assert.All(band.Elements, e => Assert.Equal(field.Bounds, e.Bounds));

        await designer.InvokeAsync(() => state.SelectedElement = field);
        var xInput = designer.FindAll(".prop-row").Single(row => row.QuerySelector(".p-label")?.TextContent == "X")
            .QuerySelector("input")!;
        xInput.Change("199");
        Assert.Equal(width, field.Bounds.Right);
        await designer.InvokeAsync(() => designer.Instance.OnGestureCommit(new()
        {
            Kind = "resize", ElementId = field.Id, BandKind = "Detail", XMm = 0, YMm = 0, WidthMm = 200, HeightMm = 70
        }));
        Assert.Equal(new Rectangle(Unit.Zero, Unit.Zero, width, stock.Height), field.Bounds);
    }

    [Fact]
    public async Task ChangePaper_ExistingOverflow_RemainsSelectableAndCanBeRepaired()
    {
        var state = new DesignerState();
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        var field = new ElementViewModel(DesignerElementKind.Label, "legacy")
        {
            X = 110.Mm(), Width = 15.Mm(), Name = "Stock number"
        };
        detail.Elements.Add(field);
        var cut = Render<ReportDesigner>(p => p.Add(c => c.InitialState, state));
        await cut.InvokeAsync(() => state.Report.PageSetup = state.Report.PageSetup with { Columns = 2 });
        Assert.Equal(110.Mm(), field.X);
        cut.Find(".layout-warning").Click();
        Assert.Same(field, state.SelectedElement);
        var x = cut.FindAll(".prop-row").Single(r => r.QuerySelector(".p-label")?.TextContent == "X");
        x.QuerySelector("input")!.Change("10");
        Assert.Empty(cut.FindAll(".outside-design-area, .layout-warning"));
        Assert.Equal(10.Mm(), field.X);
    }
}
