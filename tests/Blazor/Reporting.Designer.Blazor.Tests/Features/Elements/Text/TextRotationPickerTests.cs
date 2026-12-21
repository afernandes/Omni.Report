using Bunit;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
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
    public void Choose_ContainerAngle_PreservesChildCoordinatesAndSupportsUndo()
    {
        var container = new ElementViewModel(DesignerElementKind.Rectangle, "frame");
        _label.Content.Angle = 35;
        container.AttachChild(_label);
        var before = container.ToElement();
        var view = Render<TextRotationPicker>(p => p.Add(c => c.State, _state).Add(c => c.Items, [container]));
        view.Find("select").Change("90");
        Assert.Equal(90, container.Content.Angle);
        Assert.Equal(_label.ToElement(), Assert.Single(container.Children).ToElement());
        Assert.True(_state.History.Undo());
        Assert.Equal(before, container.ToElement());
    }

    [Fact]
    public void Apply_MixedSelection_UsesStrictestStepAndOneUndo()
    {
        var image = new ElementViewModel(DesignerElementKind.Image, "logo");
        ElementViewModel[] items = [_label, image];
        _label.Content.Angle = 13;
        Assert.Equal(90, RotationSelection.Step(items));
        Assert.False(RotationSelection.Apply(items, _state.History, 45));
        Assert.True(RotationSelection.Apply(items, _state.History, 270));
        Assert.All(items, item => Assert.Equal(270, item.Content.Angle));
        Assert.True(_state.History.Undo());
        Assert.Equal(13, _label.Content.Angle);
        Assert.Equal(0, image.Content.Angle);
        Assert.False(_state.History.Undo());
        Assert.True(_state.History.Redo());
        Assert.All(items, item => Assert.Equal(270, item.Content.Angle));
    }

    [Fact]
    public void Apply_ProtectedOrBoundSelection_RejectsEntireEdit()
    {
        _box.IsLocked = true;
        Assert.False(RotationSelection.Apply([_box, _label], _state.History, 90));
        _box.IsLocked = false;
        _box.SetPropertyExpression("Angle", "Fields.Turn");
        Assert.False(RotationSelection.Apply([_box, _label], _state.History, 90));
        Assert.Equal(0, _label.Content.Angle);
        Assert.False(_state.History.Undo());
    }

    [Fact]
    public void Choose_FormattedText_OffersOnlyQuarterTurnsInToolbarAndGrid()
    {
        _box.Content.Paragraphs = new([new TextParagraph(new([new TextRun("Invoice")]))]);
        var view = Picker();
        Assert.Empty(view.FindAll("input"));
        view.Find("select").Change("270");
        Assert.Equal(270, _box.Content.Angle);
        var context = new PropertyOptionContext(_box.ToElement(), [], null);
        var options = new PropertyEditorRegistry().OptionsFor(context, "Angle", true);
        Assert.NotNull(options);
        Assert.False(options.AllowCustomText);
        Assert.Equal([0d, 90d, 180d, 270d], options.Items.Select(item => (double)item.Value!).ToArray());
        Assert.True(_state.History.Undo());
        Assert.Equal(0, _box.Content.Angle);
    }

    [Fact]
    public void Change_DecimalAngle_PreservesPrecisionAndRejectsOutOfRangeInput()
    {
        var view = Picker();
        view.Find("input").Change("35.5");
        Assert.Equal(35.5, _box.Content.Angle);
        Assert.Equal(35.5, _label.Content.Angle);
        Assert.NotEmpty(view.Find("[role=status]").TextContent);
        view.Find("button").Click();
        Assert.Equal(125.5, _box.Content.Angle);
        view.Find("input").Change("360");
        Assert.Single(view.FindAll("[role=alert]"));
        Assert.Equal(125.5, _box.Content.Angle);
        Assert.True(_state.History.Undo());
        Assert.Equal(35.5, _label.Content.Angle);
    }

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
