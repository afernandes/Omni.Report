using Bunit;
using Reporting.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Samples.ExpiryBadge;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ComponentInsertionTests : BunitContext
{
    private readonly DesignerState _state = new()
    {
        Components = ReportComponentCatalog.Empty.With<ExpiryBadgeElement>()
    };

    public ComponentInsertionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
    }

    [Fact]
    public async Task Insert_ExternalComponentByClickAndDrop_CreatesIndependentHistoryEntries()
    {
        var detail = _state.Report.FindBand(DesignerBandKind.Detail)!;
        _state.ActiveBand = detail;
        var view = Render<ReportDesigner>(p => p.Add(d => d.InitialState, _state));
        const string kind = "sample.expiry-badge";

        view.Find($".tbx-item[data-kind='{kind}']").Click();
        var clicked = Assert.Single(detail.Elements);
        Assert.IsType<ExpiryBadgeElement>(clicked.ToElement());
        Assert.Equal(Unit.FromMm(15), clicked.X);

        await view.InvokeAsync(() => view.Instance.OnToolboxDrop(new()
        {
            Kind = kind,
            BandKind = "Detail",
            XMm = 45,
            YMm = 0
        }));

        var dropped = detail.Elements.Last();
        Assert.IsType<ExpiryBadgeElement>(dropped.ToElement());
        Assert.NotEqual(clicked.Id, dropped.Id);
        Assert.Equal(Unit.FromMm(45), dropped.X);
        Assert.Same(dropped, _state.SelectedElement);
        Assert.True(await view.InvokeAsync(() => _state.History.Undo()));
        Assert.Same(clicked, Assert.Single(detail.Elements));
        Assert.True(await view.InvokeAsync(() => _state.History.Redo()));
        Assert.Same(dropped, detail.Elements.Last());
    }

    [Fact]
    public void Insert_PageNumberWithoutActiveBand_UsesFooterAndPreservesBinding()
    {
        _state.ActiveBand = null;
        var view = Render<ReportDesigner>(p => p.Add(d => d.InitialState, _state));
        view.Find(".tbx-item[title='Current page number']").Click();

        var footer = _state.Report.FindBand(DesignerBandKind.PageFooter)!;
        var element = Assert.Single(footer.Elements);
        Assert.Equal(DesignerElementKind.TextBox, element.Kind);
        Assert.Equal("{Page.Number}", element.Expression);
        Assert.Same(footer, _state.ActiveBand);
        Assert.Same(element, _state.SelectedElement);
    }
}
