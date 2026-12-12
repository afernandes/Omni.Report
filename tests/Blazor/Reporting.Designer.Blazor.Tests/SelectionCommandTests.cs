using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class SelectionCommandTests
{
    private readonly DesignerState _state = new();
    private readonly BandViewModel _band;
    private readonly SelectionCommands _commands;

    public SelectionCommandTests()
    {
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        _band = _state.Report.FindBand(DesignerBandKind.Detail)!;
        _commands = new SelectionCommands(_state);
        for (int i = 0; i < 4; i++)
        {
            _band.AddElement(new ElementViewModel(DesignerElementKind.Label, $"label-{i}")
            {
                Width = Unit.FromMm(20),
                Height = Unit.FromMm(5)
            });
        }
        _state.SelectMany([_band.Elements[1], _band.Elements[3]]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delete_NonAdjacentSelection_RestoresOriginalOrderInOneStep(bool cut)
    {
        var original = _band.Elements.ToArray();
        _commands.Delete(cut);
        Assert.Equal(2, _band.Elements.Count);
        Assert.Equal(cut ? 2 : 0, _state.Clipboard.Count);
        Assert.True(_state.History.Undo());
        Assert.Equal(original, _band.Elements.ToArray());
        Assert.False(_state.History.CanUndo);
        Assert.True(_state.History.Redo());
        Assert.Equal([original[0], original[2]], _band.Elements.ToArray());
    }

    [Fact]
    public void Delete_MixedLockedSelection_LeavesAllItemsAndClipboardUnchanged()
    {
        _band.Elements[1].IsLocked = true;
        _commands.Delete(cut: true);
        Assert.Empty(_state.Clipboard);
        Assert.Equal(4, _band.Elements.Count);
        Assert.False(_state.History.CanUndo);
        _commands.Copy();
        Assert.Equal(2, _state.Clipboard.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paste_MultipleItemsAndBandGrowth_UndoesTogether(bool duplicate)
    {
        _band.Height = Unit.FromMm(2);
        _commands.Copy();
        _commands.Paste(duplicate);
        Assert.Equal(6, _band.Elements.Count);
        Assert.Equal(Unit.FromMm(5), _band.Height);
        Assert.True(_state.History.Undo());
        Assert.Equal(4, _band.Elements.Count);
        Assert.Equal(Unit.FromMm(2), _band.Height);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void Push_LaterCommandFails_RevertsPreviousChangesAndPreservesHistory()
    {
        var element = _band.Elements[0];
        var move = new MoveElementCommand(element, Unit.FromMm(10), Unit.Zero);
        var missing = new ElementViewModel(DesignerElementKind.Label, "missing");
        var action = new CompositeCommand("Edit", [move, new RemoveElementCommand(_band, missing)]);
        Assert.Throws<InvalidOperationException>(() => _state.History.Push(action));
        Assert.Equal(Unit.Zero, element.X);
        Assert.False(_state.History.CanUndo);
    }
}
