using FluentAssertions;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public class CommandTests
{
    [Fact]
    public void Add_command_appends_element_undo_removes()
    {
        var band = new BandViewModel(DesignerBandKind.Detail, Unit.FromMm(8));
        var element = new ElementViewModel(DesignerElementKind.Label, "x") { Text = "X" };
        var history = new CommandHistory();
        history.Push(new AddElementCommand(band, element));
        band.Elements.Should().ContainSingle();
        history.CanUndo.Should().BeTrue();
        history.Undo();
        band.Elements.Should().BeEmpty();
        history.CanRedo.Should().BeTrue();
        history.Redo();
        band.Elements.Should().ContainSingle();
    }

    [Fact]
    public void Move_command_changes_position_and_undoes()
    {
        var element = new ElementViewModel(DesignerElementKind.Label, "x")
        {
            X = Unit.FromMm(10),
            Y = Unit.FromMm(20),
        };
        var history = new CommandHistory();
        history.Push(new MoveElementCommand(element, Unit.FromMm(50), Unit.FromMm(60)));
        element.X.ToMm().Should().BeApproximately(50, 0.1);
        element.Y.ToMm().Should().BeApproximately(60, 0.1);
        history.Undo();
        element.X.ToMm().Should().BeApproximately(10, 0.1);
        element.Y.ToMm().Should().BeApproximately(20, 0.1);
    }

    [Fact]
    public void Resize_command_changes_size_and_undoes()
    {
        var element = new ElementViewModel(DesignerElementKind.Label, "x")
        {
            Width = Unit.FromMm(40),
            Height = Unit.FromMm(6),
        };
        var history = new CommandHistory();
        history.Push(new ResizeElementCommand(element, Unit.FromMm(80), Unit.FromMm(12)));
        element.Width.ToMm().Should().BeApproximately(80, 0.1);
        element.Height.ToMm().Should().BeApproximately(12, 0.1);
        history.Undo();
        element.Width.ToMm().Should().BeApproximately(40, 0.1);
    }

    [Fact]
    public void Change_property_command_round_trips()
    {
        var element = new ElementViewModel(DesignerElementKind.TextBox, "x") { Expression = "old" };
        var history = new CommandHistory();
        history.Push(new ChangePropertyCommand<string>("Edit expression",
            () => element.Expression, v => element.Expression = v, "new"));
        element.Expression.Should().Be("new");
        history.Undo();
        element.Expression.Should().Be("old");
        history.Redo();
        element.Expression.Should().Be("new");
    }

    [Fact]
    public void History_clears_redo_on_new_push()
    {
        var band = new BandViewModel(DesignerBandKind.Detail, Unit.FromMm(8));
        var history = new CommandHistory();
        history.Push(new AddElementCommand(band, new ElementViewModel(DesignerElementKind.Label, "a")));
        history.Undo();
        history.CanRedo.Should().BeTrue();
        history.Push(new AddElementCommand(band, new ElementViewModel(DesignerElementKind.Label, "b")));
        history.CanRedo.Should().BeFalse();
    }

    [Fact]
    public void History_respects_limit()
    {
        var band = new BandViewModel(DesignerBandKind.Detail, Unit.FromMm(8));
        var history = new CommandHistory { Limit = 5 };
        for (int i = 0; i < 10; i++)
        {
            history.Push(new AddElementCommand(band, new ElementViewModel(DesignerElementKind.Label, $"id{i}")));
        }
        int undos = 0;
        while (history.Undo()) undos++;
        undos.Should().Be(5);
    }
}
