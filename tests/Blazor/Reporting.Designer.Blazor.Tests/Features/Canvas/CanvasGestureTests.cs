using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class CanvasGestureTests : BunitContext
{
    private readonly DesignerState _state = new();
    private readonly BandViewModel _detail;
    private readonly IRenderedComponent<ReportDesigner> _designer;

    public CanvasGestureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        _detail = _state.Report.FindBand(DesignerBandKind.Detail)!;
        _detail.AddElement(new ElementViewModel(DesignerElementKind.Label, "title")
        {
            Width = Unit.FromMm(20),
            Height = Unit.FromMm(5)
        });
        _designer = Render<ReportDesigner>(p => p.Add(d => d.InitialState, _state));
    }

    [Fact]
    public async Task Render_LockChanges_RebindsOnlyTheAffectedElement()
    {
        var canvas = _designer.FindComponent<BandCanvas>();
        var handles = JSInterop.Invocations["omniDesigner.attachBandResize"].Count;
        var elements = JSInterop.Invocations["omniDesigner.attachElement"].Count;
        var label = Assert.Single(_detail.Elements);

        await _designer.InvokeAsync(() => label.IsLocked = true);
        canvas.Render();
        Assert.Single(canvas.FindAll(".el.is-locked"));
        await _designer.InvokeAsync(() => label.IsLocked = false);
        canvas.Render();

        Assert.Empty(canvas.FindAll(".el.is-locked"));
        Assert.Equal(handles, JSInterop.Invocations["omniDesigner.attachBandResize"].Count);
        Assert.Equal(elements + 2, JSInterop.Invocations["omniDesigner.attachElement"].Count);
    }

    [Fact]
    public void Render_ReplacementReportWithReusedIds_RebindsHandlesAndElementsOnce()
    {
        var canvas = _designer.FindComponent<BandCanvas>();
        var replacement = new ReportDefinitionViewModel("Invoices");
        replacement.FindBand(DesignerBandKind.Detail)!.AddElement(
            new ElementViewModel(DesignerElementKind.Label, "title"));
        var handles = JSInterop.Invocations["omniDesigner.attachBandResize"].Count;
        var elements = JSInterop.Invocations["omniDesigner.attachElement"].Count;

        canvas.Render(p => p.Add(c => c.Report, replacement));
        canvas.Render(p => p.Add(c => c.Report, replacement));

        Assert.Equal(handles + replacement.Bands.Count, JSInterop.Invocations["omniDesigner.attachBandResize"].Count);
        Assert.Equal(elements + 1, JSInterop.Invocations["omniDesigner.attachElement"].Count);
    }

    [Fact]
    public async Task TryCommitGestureAsync_UnknownSibling_RejectsEntireMove()
    {
        var before = await _designer.InvokeAsync(() => _state.Save());
        var accepted = await _designer.InvokeAsync(() => _designer.Instance.TryCommitGestureAsync(new()
        {
            Kind = "move",
            BandKind = "Detail",
            ElementId = "title",
            XMm = 12,
            Siblings = [new() { BandKind = "Detail", ElementId = "missing", XMm = 24 }]
        }));

        Assert.False(accepted);
        Assert.False(_state.History.CanUndo);
        Assert.Equal(before, await _designer.InvokeAsync(() => _state.Save()));
    }

    [Fact]
    public async Task TryCommitGestureAsync_ResizeBeyondBand_UndoesGrowthAndResizeTogether()
    {
        var before = await _designer.InvokeAsync(() => _state.Save());
        var height = _detail.Height + Unit.FromMm(10);
        var accepted = await _designer.InvokeAsync(() => _designer.Instance.TryCommitGestureAsync(new()
        {
            Kind = "resize",
            BandKind = "Detail",
            ElementId = "title",
            WidthMm = 30,
            HeightMm = height.ToMm()
        }));

        Assert.True(accepted);
        Assert.Equal(height, _detail.Height);
        Assert.Equal(height, Assert.Single(_detail.Elements).Height);
        Assert.True(await _designer.InvokeAsync(() => _state.History.Undo()));
        Assert.Equal(before, await _designer.InvokeAsync(() => _state.Save()));
    }

    [Fact]
    public async Task OnFieldDrop_NestedField_SelectsNewTextBoxAndPreservesExpression()
    {
        await _designer.InvokeAsync(() => _designer.Instance.OnFieldDrop(new()
        {
            BandKind = "Detail",
            FieldName = "Customer.Name",
            XMm = 30,
            YMm = 2
        }));

        var field = _detail.Elements.Last();
        Assert.Same(field, _state.SelectedElement);
        Assert.Equal(DesignerElementKind.TextBox, field.Kind);
        Assert.Equal("Customer_Name", field.Name);
        Assert.Equal("{Fields.Customer.Name}", field.Expression);
        Assert.True(await _designer.InvokeAsync(() => _state.History.Undo()));
        Assert.Equal("title", Assert.Single(_detail.Elements).Id);
    }
}
