using Bunit;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class OutlineHistoryTests : BunitContext
{
    [Fact]
    public async Task Delete_SelectedOutlineItem_RestoresOriginalPositionOnUndoAndRemovesOnRedo()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        var detail = state.Report.FindBand(DesignerBandKind.Detail)!;
        var title = new ElementViewModel(DesignerElementKind.Label, "title");
        var price = new ElementViewModel(DesignerElementKind.TextBox, "price");
        detail.AddElement(title);
        detail.AddElement(price);
        var view = Render<ReportDesigner>(p => p.Add(d => d.InitialState, state));

        view.FindAll(".right-panel .panel-tab")[1].Click();
        view.Find("[data-outline-id='title'] .outline-label").Click();
        Assert.Same(title, state.SelectedElement);
        view.Find("[data-outline-id='title'] .outline-del").Click();

        Assert.Same(price, Assert.Single(detail.Elements));
        Assert.Null(state.SelectedElement);
        Assert.True(await view.InvokeAsync(() => state.History.Undo()));
        Assert.Equal(new[] { title, price }, detail.Elements.ToArray());
        Assert.Single(view.FindAll("[data-outline-id='title']"));
        Assert.True(await view.InvokeAsync(() => state.History.Redo()));
        Assert.Same(price, Assert.Single(detail.Elements));
        Assert.Empty(view.FindAll("[data-outline-id='title']"));
    }
}
