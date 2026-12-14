using Bunit;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class BandDialogTests : BunitContext
{
    public BandDialogTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(true, "Fields.Product")]
    [InlineData(false, "Fields.Customer")]
    public void SelectField_GroupBinding_CommitsOnlyOnApply(bool apply, string expected)
    {
        var band = new BandViewModel(DesignerBandKind.GroupHeader, Unit.FromMm(8))
        {
            GroupExpression = "Fields.Customer"
        };
        var source = new DesignerDataSource("Orders",
        [
            new DesignerField("Customer", DesignerFieldType.Text),
            new DesignerField("Product", DesignerFieldType.Text)
        ]);
        var closed = false;
        var view = Render<GroupBindingDialog>(p => p
            .Add(c => c.Visible, true)
            .Add(c => c.Band, band)
            .Add(c => c.DataSources, [source])
            .Add(c => c.OnClosed, () => { closed = true; }));

        view.Find("select").Change("Fields.Product");
        Assert.Equal("Fields.Customer", band.GroupExpression);
        view.Find(apply ? ".btn.primary" : ".btn:not(.primary):not(.ds-danger)").Click();

        Assert.True(closed);
        Assert.Equal(expected, band.GroupExpression);
    }

    [Fact]
    public void EditHeight_FlowDetail_RequestsHeightExpressionWithoutChangingDimensions()
    {
        var band = new BandViewModel(DesignerBandKind.Detail, Unit.FromMm(8));
        string? path = null;
        var view = Render<BandPropertiesDialog>(p => p
            .Add(c => c.Visible, true)
            .Add(c => c.Band, band)
            .Add(c => c.OnEditExpression, value => { path = value; }));

        view.Find(".bp-fx").Click();

        Assert.Equal("Height", path);
        Assert.Equal(Unit.FromMm(8), band.Height);
        Assert.Empty(band.PropertyExpressions);
    }
}
