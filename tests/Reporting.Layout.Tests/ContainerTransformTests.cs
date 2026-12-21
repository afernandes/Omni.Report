using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Xunit;

namespace Reporting.Layout.Tests;

public sealed class ContainerTransformTests
{
    private static readonly Rectangle Frame = new(new(101), new(203), new(501), new(812));

    [Fact]
    public void Compose_QuarterTurns_PreservesOddDimensionsAndOutsidePoints()
    {
        var point = new Point(new(-11), new(27));
        var rect = new Rectangle(point.X, point.Y, new(105), new(203));
        var frame = new ContainerTransform(Frame, 0);
        for (int i = 0; i < 4; i++)
        {
            var child = new ContainerTransform(frame.LocalBounds, 90);
            var composed = frame.Compose(child);
            Assert.Equal(frame.Project(child.Project(rect)), composed.Project(rect));
            Assert.Equal(point, composed.Inverse(composed.Project(point)));
            frame = composed;
        }
        Assert.Equal(new ContainerTransform(Frame, 0), frame);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerTransform(Frame, 45));
    }

    [Fact]
    public void DrawContainer_NestedFrames_ProjectsLinesAndRetainsClips()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        var inner = new Rectangle(new(2), new(7), new(100), new(210));
        var start = new Point(new(11), new(13));
        var end = new Point(new(31), new(53));
        recorder.DrawPage(PhysicalPageSetup.A4Portrait, page =>
            page.Container(Frame, 90, group =>
                group.Context.DrawContainer(inner, 180, child =>
                {
                    child.DrawLine(start, end, PenStyle.Default);
                    child.DrawText("Item", inner, TextStyle.Default with { Angle = 90 });
                }, new Unit(3)), new Unit(7)));
        var items = Assert.Single(recorder.Pages).Primitives;
        var line = Assert.IsType<DrawLinePrimitive>(items[0]);
        Assert.Equal(new Point(new(398), new(294)), line.From);
        Assert.Equal(new Point(new(438), new(274)), line.To);
        Assert.Equal(Frame, line.ClipBounds);
        Assert.Equal(new Unit(7), line.ClipCornerRadius);
        Assert.Equal(new Unit(3), Assert.Single(line.AdditionalClips).CornerRadius);
        Assert.Equal(0, Assert.IsType<DrawTextPrimitive>(items[1]).Style.Angle);
    }

    [Fact]
    public void DrawContainer_ThrowingCallback_RestoresParentClipAndOrigin()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.BeginPage(PhysicalPageSetup.A4Portrait);
        Assert.Throws<InvalidOperationException>(() => recorder.DrawContainer(Frame, 90, child =>
        {
            child.PushClip(Frame, Unit.Zero);
            throw new InvalidOperationException("Aborted drawing");
        }));
        recorder.DrawRectangle(Frame, PenStyle.Default, null);
        recorder.EndPage();
        var item = Assert.Single(Assert.Single(recorder.Pages).Primitives);
        Assert.Null(item.ClipBounds);
        Assert.Equal(Frame, item.Bounds);
    }
}
