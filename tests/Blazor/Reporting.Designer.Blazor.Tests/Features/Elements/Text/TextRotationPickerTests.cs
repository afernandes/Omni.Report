using Bunit;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TextRotationPickerTests : BunitContext
{
    private readonly DesignerState _state = new();
    private readonly ElementViewModel _label = new(DesignerElementKind.Label, "heading");
    private readonly ElementViewModel _box = new(DesignerElementKind.TextBox, "amount");

    private IRenderedComponent<TextRotationPicker> Picker() =>
        Render<TextRotationPicker>(p => p.Add(c => c.State, _state).Add(c => c.Items, [_label, _box]));

    [Fact]
    public void Rotate_MixedAngles_UndoesAndRedoesAsOneOperation()
    {
        _box.Content.Angle = 270;
        var view = Picker();
        Assert.Contains("Mixed values", view.Markup);
        view.Find("button").Click();
        Assert.Equal(90, _label.Content.Angle);
        Assert.Equal(0, _box.Content.Angle);
        Assert.True(_state.History.Undo());
        Assert.Equal(0, _label.Content.Angle);
        Assert.Equal(270, _box.Content.Angle);
        Assert.True(_state.History.Redo());
        Assert.Equal(90, _label.Content.Angle);
        Assert.Equal(0, _box.Content.Angle);
        view.Find("select").Change("180");
        Assert.Equal(180, _label.Content.Angle);
        Assert.Equal(180, _box.Content.Angle);
    }

    [Fact]
    public void Choose_ExistingConflict_AllowsResetWithoutChangingSizing()
    {
        _box.Content.Angle = 90;
        _box.Content.CanGrow = true;
        var view = Picker();
        view.Find("select").Change("0");
        Assert.Equal(0, _box.Content.Angle);
        Assert.True(_box.Content.CanGrow);
        Assert.True(_state.History.Undo());
        Assert.Equal(90, _box.Content.Angle);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    public void Choose_ConflictingLayout_ProtectsEntireSelection(bool grow, bool shrink, bool breaks)
    {
        _box.Content.CanGrow = grow;
        _box.Content.CanShrink = shrink;
        _box.Content.CanBreak = breaks;
        var view = Picker();
        Assert.NotEmpty(view.Find("[role=status]").TextContent);
        Assert.True(view.Find("button").HasAttribute("disabled"));
        Assert.True(view.Find("option[value='90']").HasAttribute("disabled"));
        Assert.True(view.Find("option[value='270']").HasAttribute("disabled"));
        Assert.Equal(breaks, view.Find("option[value='180']").HasAttribute("disabled"));
        view.Find("select").Change("90");
        Assert.Equal(0, _label.Content.Angle);
        Assert.Equal(0, _box.Content.Angle);
        Assert.False(_state.History.Undo());
    }

    [Fact]
    public void Choose_BoundAngle_PreservesExpressionAndLiterals()
    {
        _box.SetPropertyExpression("Angle", "Fields.Turn");
        var view = Picker();
        Assert.True(view.Find("select").HasAttribute("disabled"));
        Assert.True(view.Find("button").HasAttribute("disabled"));
        view.Find("select").Change("180");
        Assert.Equal("Fields.Turn", _box.GetPropertyExpression("Angle"));
        Assert.Equal(0, _label.Content.Angle);
        Assert.False(_state.History.Undo());
    }
}
