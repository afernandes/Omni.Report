using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Features.Groups;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class GroupCommandsTests
{
    private readonly DesignerState _state = new();
    private readonly BandViewModel _band;

    public GroupCommandsTests()
    {
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        _band = _state.Report.FindBand(DesignerBandKind.Detail)!;
    }

    private ElementViewModel Add(string id, int x, int y, DesignerElementKind kind = DesignerElementKind.Label)
    {
        var item = new ElementViewModel(kind, id)
        {
            Bounds = new Rectangle(new Unit(x), new Unit(y), new Unit(100), new Unit(100))
        };
        _band.AddElement(item);
        return item;
    }

    [Fact]
    public void Group_ReversedNonAdjacentSelection_PreservesStackAndRestoresOriginalOrderOnUndo()
    {
        var first = Add("first", 20, 40);
        var other = Add("other", 30, 30);
        var last = Add("last", 120, 140);
        var original = last.Bounds;
        _state.SelectMany([last, first]);
        GroupCommands.Apply(_state, false);
        var group = _band.Elements[0];
        Assert.Equal([first, last], group.Children.ToArray());
        Assert.Equal(new Unit(100), last.X);
        Assert.Equal(new Unit(100), last.Y);
        Assert.Equal(original, GroupEdit.Frame(group).Project(last.Bounds));
        Assert.True(_state.History.Undo());
        Assert.Equal([first, other, last], _band.Elements.ToArray());
        Assert.Null(last.ParentElement);
        Assert.Equal(original, last.Bounds);
        Assert.True(_state.History.Redo());
        Assert.Same(group, last.ParentElement);
    }

    [Theory]
    [InlineData(0, 20, 40)]
    [InlineData(90, 120, 40)]
    [InlineData(180, 120, 140)]
    [InlineData(270, 20, 140)]
    public void Ungroup_RotatedFrame_ProjectsChildAndRestoresLocalCoordinatesOnUndo(int angle, int x, int y)
    {
        var first = Add("first", 20, 40);
        var last = Add("last", 120, 140);
        _state.SelectMany([first, last]);
        GroupCommands.Apply(_state, false);
        var group = Assert.Single(_band.Elements);
        group.Content.Angle = angle;
        first.Content.Angle = 90;
        Assert.Null(GroupCommands.Check(_state, true));
        GroupCommands.Apply(_state, true);
        Assert.Equal([first, last], _band.Elements.ToArray());
        Assert.Equal(new Unit(x), first.X);
        Assert.Equal(new Unit(y), first.Y);
        Assert.Equal((angle + 90) % 360, first.Content.Angle);
        Assert.True(_state.History.Undo());
        Assert.Same(group, first.ParentElement);
        Assert.Equal(Unit.Zero, first.X);
        Assert.Equal(Unit.Zero, first.Y);
        Assert.Equal(90, first.Content.Angle);
        Assert.True(_state.History.Redo());
        Assert.Equal(new Unit(x), first.X);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public async Task Group_ReopenedDefinition_MatchesCodeFirstAndCanvas(int angle)
    {
        var flat = ReportBuilder.Create("Box").Detail(d => d.Height(40)
            .Label("A").Bounds(0, 0, 12.7, 12.7)
            .Label("B").Bounds(12.7, 12.7, 12.7, 12.7)).Build();
        _state.LoadDefinition(flat.Definition);
        _state.SelectMany(_state.Report.FindBand(DesignerBandKind.Detail)!.Elements);
        GroupCommands.Apply(_state, false);
        var group = Assert.Single(_state.SelectedElements);
        group.Content.Angle = angle;
        var serializer = new OmniJsonSerializer();
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(_state.BuildDefinition()));
        var actual = Assert.Single((await new Report(reopened, flat.DataSources).PaginateAsync()).Pages);

        var expected = ReportBuilder.Create("Box").Detail(d => d.Height(40)
            .Rectangle(c => c.Label("A").Bounds(0, 0, 12.7, 12.7)
                .Label("B").Bounds(12.7, 12.7, 12.7, 12.7))
            .Bounds(0, 0, 25.4, 25.4).Angle(angle)).Build();
        var page = Assert.Single((await expected.PaginateAsync()).Pages);
        var frame = Assert.Single(page.Primitives.OfType<DrawRectanglePrimitive>()).Bounds;
        using var renderer = new SkiaRenderingContext();
        using var canvas = new RecordingRenderingContext(renderer);
        canvas.BeginPage(PageSetup.A4Portrait);
        canvas.DrawContainer(frame, angle, local =>
        {
            local.DrawText("A", new Rectangle(Unit.Zero, Unit.Zero, 12.7.Mm(), 12.7.Mm()), TextStyle.Default);
            local.DrawText("B", new Rectangle(12.7.Mm(), 12.7.Mm(), 12.7.Mm(), 12.7.Mm()), TextStyle.Default);
        });
        canvas.EndPage();

        static (string, Rectangle, double) Geometry(DrawTextPrimitive t) => (t.Text, t.Bounds, t.Style.Angle);
        var output = actual.Primitives.OfType<DrawTextPrimitive>().Select(Geometry).ToArray();
        Assert.Equal(2, output.Length);
        Assert.Equal(page.Primitives.OfType<DrawTextPrimitive>().Select(Geometry), output);
        Assert.Equal(Assert.Single(canvas.Pages).Primitives.OfType<DrawTextPrimitive>().Select(Geometry), output);
    }

    [Fact]
    public void Transfer_RotatedContainer_PreservesPositionAndRejectsCycles()
    {
        var parent = Add("parent", 0, 0, DesignerElementKind.Rectangle);
        parent.Width = new Unit(400);
        parent.Content.Angle = 90;
        var child = Add("child", 300, 0, DesignerElementKind.Rectangle);
        var original = child.Bounds;
        var command = GroupCommands.Transfer(_state.Report, child, _band, parent, 0);
        Assert.NotNull(command);
        _state.History.Push(command);
        Assert.Equal(original, GroupEdit.Frame(child).Bounds);
        Assert.Equal(270, child.Content.Angle);
        Assert.Null(GroupCommands.Transfer(_state.Report, parent, _band, child, 0));
        _state.SelectedElement = child;
        Assert.Same(parent, _state.EditingGroup);
        _state.LeaveGroup();
        Assert.Same(parent, _state.SelectedElement);
        Assert.True(_state.History.Undo());
        Assert.Null(child.ParentElement);
        Assert.Equal(original, child.Bounds);
        Assert.Equal(0, child.Content.Angle);
    }

    [Fact]
    public void Ungroup_LockedOrBoundChild_LeavesGroupIntact()
    {
        var first = Add("first", 20, 40);
        var last = Add("last", 120, 140);
        _state.SelectMany([first, last]);
        GroupCommands.Apply(_state, false);
        var group = Assert.Single(_band.Elements);
        first.IsLocked = true;
        Assert.NotNull(GroupCommands.Check(_state, true));
        first.IsLocked = false;
        group.Content.Angle = 90;
        first.SetPropertyExpression("Angle", "Fields.Turn");
        GroupCommands.Apply(_state, true);
        Assert.Same(group, Assert.Single(_band.Elements));
        Assert.Equal(2, group.Children.Count);
    }
}
