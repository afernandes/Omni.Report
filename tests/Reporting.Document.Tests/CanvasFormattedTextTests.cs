using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;
using Xunit;

namespace Reporting.Document.Tests;

public sealed class CanvasFormattedTextTests
{
    [Fact]
    public void MeasureFormattedText_RecordAndReplay_KeepsOneSearchableBlockWithoutReinvokingAuthor()
    {
        int calls = 0;
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PhysicalPageSetup.A4Portrait, page =>
        {
            var block = page.MeasureFormattedText(t =>
            {
                calls++;
                t.At(10, 15).Width(120).Literal("Order ").Literal("123", r => r.Bold().Color(Color.Blue))
                    .Paragraph(p => p.SpaceBefore(1).Literal("{Total}", r => r.Italic().BackgroundColor(Color.Red)));
            });
            Assert.Equal(block.Content.Height, block.Bounds.Height);
            block.Draw(page.Context);
            page.Context.DrawText("Footer", new Rectangle(10.Mm(), 60.Mm(), 50.Mm(), 10.Mm()), TextStyle.Default);
        });
        var report = recorder.ToRenderedReport("Order");
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        var reopened = RenderedReportFile.Load(stream);
        var blocks = reopened.Pages[0].Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(2, blocks.Length);
        Assert.Equal("Order 123\n{Total}", blocks[0].Text);
        Assert.Equal(2, blocks[0].Lines.Count);
        Assert.Equal(Color.Blue, blocks[0].Lines[0].Fragments[1].Style.ForeColor);
        Assert.Equal(10.Mm(), blocks[0].Bounds.X);
        Assert.Equal("Footer", blocks[1].Text);
        using var replay = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        RenderedReportPlayer.Play(reopened, replay);
        Assert.Contains(replay.Pages[0].Primitives, p => p is DrawRectanglePrimitive);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void FormattedText_ExplicitHeight_AlignsAndRecordsTheClipBox()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PhysicalPageSetup.A4Portrait, page =>
        {
            Assert.Throws<InvalidOperationException>(() => page.FormattedText(t => t.Literal("Missing width")));
            page.FormattedText(t => t.At(1, 2).Size(75, 30).Literal("Bottom")
                .Style(TextStyle.Default with { VerticalAlignment = VerticalAlignment.Bottom }));
        });
        var block = Assert.IsType<DrawTextPrimitive>(Assert.Single(recorder.Pages[0].Primitives));
        Assert.Equal(30.Mm(), block.Lines[0].Top + block.Lines[0].Height);
    }
}
