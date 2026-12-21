using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class ContainerRotationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void DrawContainer_FormattedText_MatchesRecordedPixels(int angle)
    {
        var setup = new PageSetup(new PaperSize("Label", 80.Mm(), 80.Mm()));
        var frame = new Rectangle(5.Mm(), 8.Mm(), 45.Mm(), 60.Mm());
        using var direct = new SkiaRenderingContext(96);
        using var recording = new RecordingRenderingContext(direct);
        void Draw(IRenderingContext context) => context.DrawPage(setup, page =>
            page.Container(frame, angle, group => group.FormattedText(t => t.At(2, 4).Size(35, 20)
                .Paragraph(p => p.Literal("Inventory", r => r.Bold()))
                .Paragraph(p => p.Literal("Shelf", r => r.BackgroundColor(Styling.Color.Red))))));

        Draw(direct);
        Draw(recording);
        var page = Assert.Single(recording.Pages);
        var text = Assert.IsType<DrawTextPrimitive>(Assert.Single(page.Primitives));
        Assert.Equal(frame, text.ClipBounds);
        Assert.Equal(angle, text.Style.Angle);
        Assert.True(text.Lines.Count >= 2);
        using var replay = new SkiaRenderingContext(96);
        RenderedReportPlayer.PlayPage(page, replay);
        Assert.Equal(direct.GetPagePng(0), replay.GetPagePng(0));
    }

    [Fact]
    public async Task PaginateAsync_RotatedSubreport_FailsBeforeEmittingPartialContent()
    {
        var report = ReportBuilder.Create("Invalid")
            .Detail(d => d.Height(50).Rectangle(c => c.Subreport("Detail").Bounds(0, 0, 30, 15))
                .Bounds(0, 0, 40, 40).Angle(90)).Build();
        await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => report.PaginateAsync());
    }

    [Fact]
    public async Task PaginateAsync_QuarterTurn_RotatesSymbolsAndFreeTextInsideFixedFrame()
    {
        var report = ReportBuilder.Create("Item")
            .Detail(d => d.Height(60).Rectangle(c => c
                .Label("Item").Bounds(1, 2, 10, 10).Angle(35)
                .Image(bytes: [1, 2, 3]).Bounds(12, 1, 8, 5).Angle(270)
                .Barcode("'BOX'").Bounds(0, 13, 40, 15))
                .Bounds(5, 3, 30, 50).Angle(90)).Build();
        var items = Assert.Single((await report.PaginateAsync()).Pages).Primitives;
        var image = Assert.Single(items.OfType<DrawImagePrimitive>());
        Assert.Equal(0, image.Angle);
        Assert.Equal(5.Mm(), image.Bounds.Width);
        Assert.Equal(8.Mm(), image.Bounds.Height);
        Assert.Equal([125d, 90d], items.OfType<DrawTextPrimitive>().Select(t => t.Style.Angle).ToArray());
        Assert.Equal(30.Mm(), image.ClipBounds!.Value.Width);
    }

    [Fact]
    public async Task PaginateAsync_NestedFrames_ProjectsPositionAndComposesAngles()
    {
        var report = ReportBuilder.Create("Containers")
            .Detail(d => d.Height(100).Rectangle(outer => outer
                .Rectangle(inner => inner.Label("Part").Bounds(2, 3, 12, 5).Angle(90))
                .Bounds(5, 10, 20, 30).Angle(270))
                .Bounds(10, 15, 40, 80).Angle(90)).Build();

        var page = Assert.Single((await report.PaginateAsync()).Pages);
        var text = Assert.Single(page.Primitives.OfType<DrawTextPrimitive>());
        var outer = page.Primitives.OfType<DrawRectanglePrimitive>().First().Bounds;
        Assert.Equal(outer.X + 40.Mm() - 10.Mm() - 30.Mm() + 2.Mm(), text.Bounds.X);
        Assert.Equal(outer.Y + 5.Mm() + 3.Mm(), text.Bounds.Y);
        Assert.Equal(12.Mm(), text.Bounds.Width);
        Assert.Equal(90, text.Style.Angle);
        Assert.Equal(30.Mm(), text.ClipBounds!.Value.Width);
    }

    [Fact]
    public async Task PaginateAsync_BoundContainer_ResolvesAndValidatesEachRecord()
    {
        static Report Create(int last) => ReportBuilder.Create("Parts")
            .DataSource("Parts", new[] { new { Turn = 90 }, new { Turn = last } }).DetailDataSet("Parts")
            .Detail(d => d.Height(50).Rectangle(c => c.Label("Part").Bounds(1, 2, 20, 8))
                .Bounds(0, 0, 30, 40).Bind("Angle", "Fields.Turn")).Build();

        var pages = (await Create(270).PaginateAsync()).Pages;
        Assert.Equal([90d, 270d], pages.SelectMany(p => p.Primitives)
            .OfType<DrawTextPrimitive>().Select(t => t.Style.Angle).ToArray());
        await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => Create(45).PaginateAsync());
    }
}
