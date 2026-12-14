using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class SelectionLayoutTests
{
    private readonly DesignerState _state = new();
    private readonly ElementViewModel _first = new(DesignerElementKind.Label, "first")
    {
        Bounds = new(5.Mm(), 3.Mm(), 30.Mm(), 10.Mm())
    };
    private readonly ElementViewModel _second = new(DesignerElementKind.Label, "second")
    {
        Bounds = new(20.Mm(), 8.Mm(), 10.Mm(), 5.Mm())
    };
    private readonly SelectionCommands _selection;

    public SelectionLayoutTests()
    {
        var band = _state.Report.FindBand(DesignerBandKind.Detail)!;
        band.Elements.Add(_first);
        band.Elements.Add(_second);
        _state.SelectMany([_first, _second]);
        _selection = new(_state);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MatchSize_SelectionOrder_UsesFirstElementAndRestoresOriginalDimensions(bool width, bool height)
    {
        var original = _second.Bounds;
        _selection.Layout.MatchSize(width, height, "Match size");
        var target = _second.Bounds;
        Assert.Equal(width ? _first.Width : original.Width, target.Width);
        Assert.Equal(height ? _first.Height : original.Height, target.Height);
        Assert.Equal(original.Location, target.Location);
        Assert.True(_state.History.Undo());
        Assert.Equal(original, _second.Bounds);
        Assert.True(_state.History.Redo());
        Assert.Equal(target, _second.Bounds);
    }

    [Fact]
    public void MatchSize_LabelNearEdges_ClampsBothDimensionsToCell()
    {
        _state.Report.PageSetup = PageSetup.A4Portrait with
        {
            Columns = 2, ColumnSpacing = 4.Mm(), Labels = new(30.Mm(), 2.Mm())
        };
        var width = _state.Report.PageSetup.GetColumnWidth();
        _second.X = width - 12.Mm();
        _second.Y = 30.Mm() - 6.Mm();
        _selection.Layout.MatchSize(true, true, "Match size");
        Assert.Equal(width, _second.Bounds.Right);
        Assert.Equal(30.Mm(), _second.Bounds.Bottom);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Layout_ProtectedOrBoundMember_RejectsEntireSelection(bool locked)
    {
        var original = (_first.Bounds, _second.Bounds);
        if (locked) _second.IsLocked = true;
        else _second.SetPropertyExpression("Bounds.X", "Fields.Left");

        _selection.Layout.Align(Arrange.Op.AlignLeft, "Align left");
        _selection.Layout.MatchSize(true, true, "Match size");
        _selection.Layout.Center(horizontal: true);
        _selection.Layout.Nudge(horizontal: true, 10);

        Assert.Equal(original, (_first.Bounds, _second.Bounds));
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void Nudge_MultipleElements_UndoesAndRedoesInOneStep()
    {
        var original = (_first.X, _second.X);
        _selection.Layout.Nudge(horizontal: true, 10);
        var moved = (_first.X, _second.X);
        Assert.Equal((original.Item1 + 10.Mm(), original.Item2 + 10.Mm()), moved);
        Assert.True(_state.History.Undo());
        Assert.False(_state.History.CanUndo);
        Assert.Equal(original, (_first.X, _second.X));
        Assert.True(_state.History.Redo());
        Assert.Equal(moved, (_first.X, _second.X));
    }

    [Fact]
    public void Center_LabelSelection_UsesCellInsteadOfPage()
    {
        _state.Report.PageSetup = PageSetup.A4Portrait with
        {
            Columns = 3, ColumnSpacing = 3.Mm(), Labels = new(30.Mm(), 2.Mm())
        };
        var width = _state.Report.PageSetup.GetColumnWidth();
        _selection.Layout.Center(horizontal: true);
        _selection.Layout.Center(horizontal: false);
        foreach (var item in _state.SelectedElements)
        {
            Assert.InRange(Math.Abs((width - item.Width).Mils - 2 * item.X.Mils), 0, 1);
            Assert.InRange(Math.Abs((30.Mm() - item.Height).Mils - 2 * item.Y.Mils), 0, 1);
        }
        Assert.Equal(2, _state.History.UndoDescriptions.Count());
    }

    [Fact]
    public void Align_RepeatedOrInsufficientSelection_DoesNotAddRedundantEntries()
    {
        _selection.Layout.Align(Arrange.Op.AlignLeft, "Align left");
        _selection.Layout.Align(Arrange.Op.AlignLeft, "Align left");
        _selection.Layout.Align(Arrange.Op.DistributeH, "Distribute");
        Assert.Single(_state.History.UndoDescriptions);
        Assert.Equal(_first.X, _second.X);
    }
}
