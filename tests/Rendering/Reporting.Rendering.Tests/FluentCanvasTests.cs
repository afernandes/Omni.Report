using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using SkiaSharp;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class FluentCanvasTests
{
    [Fact]
    public void DrawPage_LocalizedWatermark_RecordsMatchingPageAndDrawingLanguage()
    {
        var messages = new ReportLanguage("fr-CA").Bind([
            new("fr", "Page.Watermark.Text", "Draft", "Brouillon"),
            new("fr", "sales.Title", "Sales", "Ventes")
        ]);
        var original = new PageWatermark { Text = new("Draft") };
        var setup = PageSetup.A4Portrait with { Watermark = original.Localize(messages) };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(setup, page => page.Text(messages, "sales.Title", "Sales", text => text.Size(50, 10)));
        var page = Assert.Single(recorder.ToRenderedReport().Pages);
        Assert.Equal("Brouillon", page.PageSetup.Watermark!.Text!.Value);
        Assert.Equal("Ventes", Assert.Single(page.Primitives.OfType<DrawTextPrimitive>()).Text);
        Assert.Equal("Draft", original.Text.Value);
    }

    [Fact]
    public void DrawPage_NumberedMessage_PreservesTheFormattedTextInTheRecording()
    {
        var messages = new Globalization.ReportLanguage("fr-CA", "en-US") { CurrencySymbol = "CAD" }
            .Bind([new("fr", "price", "{0} costs {1:C2}", "{1:C2} · {0}")],
                messages: new Dictionary<string, string> { ["price"] = "{0} costs {1:C2}" });
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.Text(messages.Tr("price", "A", 1234.50m), text => text.Size(90, 8)));
        var text = Assert.Single(recorder.ToRenderedReport().Pages[0].Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal("CAD1,234.50 · A", text.Text);
    }

    [Fact]
    public void Text_LocalizedDrawing_ResolvesBeforeRecordingAndPreservesDirectContext()
    {
        var messages = new Globalization.ReportLanguage("fr-CA", "en-US")
            .Bind([new("fr", "order", "Order", "Commande")]);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
        {
            Assert.Same(recorder, page.Context);
            page.Text(messages, "order", "Order", text => text.Size(50, 10));
            page.Text(messages.Format(1234.50m, "N2"), text => text.At(0, 12).Size(40, 10));
        });
        var labels = recorder.ToRenderedReport().Pages[0].Primitives.OfType<DrawTextPrimitive>();
        Assert.Equal(["Commande", "1,234.50"], labels.Select(item => item.Text));
    }

    [Fact]
    public void Text_ReusedColumnAndStyle_PreservesBoundsStyleAndCallOrder()
    {
        var style = new TextStyle(new Font("Arial", 11, FontStyle.Italic), Color.Blue,
            HorizontalAlignment.Right, VerticalAlignment.Middle, WordWrap: false, Padding: Thickness.Uniform(1.Pt()));
        var column = new CanvasColumn(leftMm: 12.75, rightMm: 38.5);
        var lower = column.At(yMm: 24.25, heightMm: 8);
        var upper = column.At(13.Pt(), 20.Pt());
        var width = 38.5.Mm() - 12.75.Mm();
        Assert.Equal(new Rectangle(12.75.Mm(), 24.25.Mm(), width, 8.Mm()), lower);
        Assert.Equal(new Rectangle(12.75.Mm(), 13.Pt(), width, 20.Pt()), upper);
        Assert.Equal(upper, new CanvasColumn(12.75.Mm(), 38.5.Mm()).At(13.Pt(), 20.Pt()));

        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
        {
            page.Text("Lower row", lower, style);
            page.Context.DrawLine(lower.Location, upper.Location, PenStyle.Default);
            page.Text("Upper row", upper, style);
        });

        var primitives = Assert.Single(recorder.ToRenderedReport().Pages).Primitives;
        Assert.Collection(primitives,
            item => Assert.Equal(new DrawTextPrimitive { Text = "Lower row", Bounds = lower, Style = style }, item),
            item => Assert.IsType<DrawLinePrimitive>(item),
            item => Assert.Equal(new DrawTextPrimitive { Text = "Upper row", Bounds = upper, Style = style }, item));
    }

    [Theory]
    [InlineData(ImageSizing.Fit)]
    [InlineData(ImageSizing.Stretch)]
    [InlineData(ImageSizing.Fill)]
    [InlineData(ImageSizing.Native)]
    public void DrawPage_InterleavedFluentAndDirectCommands_MatchesDirectPixels(ImageSizing sizing)
    {
        var setup = PageSetup.A4Portrait;
        var box = new Rectangle(12.Mm(), 15.Mm(), 40.Mm(), 18.Mm());
        var pen = new PenStyle(Color.Red, 2.Pt());
        var fill = new BrushStyle(Color.Blue);
        var bytes = SkiaTestHelpers.SolidColorPng(30, 8, SKColors.Orange);
        var textStyle = new TextStyle(new Font("Arial", 12, FontStyle.Bold), Color.Gray, HorizontalAlignment.Right);
        var start = new Point(10.Mm(), 8.Mm());
        var end = new Point(45.Mm(), 25.Mm());
        void Curve(IPathBuilder path) => path.MoveTo(start)
            .CubicTo(new Point(18.Mm(), 32.Mm()), new Point(36.Mm(), 2.Mm()), end);

        using var direct = new SkiaRenderingContext();
        direct.BeginPage(setup);
        direct.DrawRectangle(box, pen, BrushStyle.White);
        direct.DrawImage(bytes, box, sizing);
        direct.PushClip(box, 2.Mm());
        direct.DrawEllipse(box, null, fill);
        direct.DrawPath(Curve, pen, null);
        direct.PopClip();
        direct.DrawLine(start, end, PenStyle.Default);
        direct.DrawText("Invoice", box, textStyle);
        direct.EndPage();

        using var fluent = new SkiaRenderingContext();
        fluent.DrawPage(setup, page =>
        {
            Assert.Same(fluent, page.Context);
            Assert.Same(setup, page.Setup);
            page.Rectangle(shape => shape.At(box.Location).Size(box.Size).Stroke(pen).Fill(Color.White));
            page.Image(bytes, image => image.At(12, 15).Size(40, 18).Sizing(sizing));
            page.Clip(box, clipped =>
            {
                clipped.Ellipse(shape => shape.Bounds(box).Fill(fill));
                clipped.Path(Curve, pen);
            }, cornerRadius: 2.Mm());
            page.Context.DrawLine(start, end, PenStyle.Default);
            page.Text("Invoice", text => text.Bounds(box).Font("Arial", 12, FontStyle.Bold).Color(Color.Gray).AlignRight());
        });

        Assert.Equal(direct.GetPagePng(0), fluent.GetPagePng(0));
    }

    [Fact]
    public void DrawPage_MeasuredTextAndLine_PreservesExactUnitsAndCommandOrder()
    {
        var metrics = new AverageWidthTextMeasurer();
        using var recorder = new RecordingRenderingContext(metrics);
        const string value = "Measure the wrapped text";
        var style = TextStyle.Default with { Padding = Thickness.Uniform(1.Mm()) };
        var point = new Point(25.Pt(), 31.Pt());
        var end = new Point(11.Mm(), 13.Mm());
        var size = metrics.Measure(value, style, 14.Mm());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
        {
            page.Line(line => line.From(point).To(end));
            var measured = page.MeasureText(value, style, 14.Mm());
            page.Text(value, text => text.Style(style).Center().At(point.X, point.Y).Size(measured));
            page.Context.DrawEllipse(Rectangle.FromLocationSize(point, size), null, BrushStyle.White);
        });

        var page = Assert.Single(recorder.ToRenderedReport().Pages);
        Assert.Collection(page.Primitives,
            item =>
            {
                var line = Assert.IsType<DrawLinePrimitive>(item);
                Assert.Equal(point, line.From);
                Assert.Equal(end, line.To);
                Assert.Equal(PenStyle.Default, line.Pen);
            },
            item =>
            {
                var text = Assert.IsType<DrawTextPrimitive>(item);
                Assert.Equal(value, text.Text);
                Assert.Equal(Rectangle.FromLocationSize(point, size), text.Bounds);
                Assert.Equal(style with { HorizontalAlignment = HorizontalAlignment.Center }, text.Style);
            },
            item => Assert.IsType<DrawEllipsePrimitive>(item));
    }

    [Fact]
    public void DrawPage_CallbackThrows_RestoresNestedClipsEndsPageAndLeavesContextUsable()
    {
        using var context = new SkiaRenderingContext();
        var setup = PageSetup.A4Portrait;
        var outer = new Rectangle(10.Mm(), 10.Mm(), 20.Mm(), 20.Mm());
        var inner = new Rectangle(15.Mm(), 15.Mm(), 2.Mm(), 2.Mm());
        var large = new Rectangle(0.Mm(), 0.Mm(), 50.Mm(), 50.Mm());
        var failure = new InvalidOperationException("Drawing failed.");
        CanvasPage? captured = null;
        var thrown = Assert.Throws<InvalidOperationException>(() => context.DrawPage(setup, page =>
        {
            captured = page;
            page.Clip(outer, clipped =>
            {
                Assert.Throws<FormatException>(() => clipped.Clip(inner, nested => throw new FormatException()));
                clipped.Rectangle(shape => shape.Bounds(large).Fill(Color.Red));
            });
            page.Line(line => line.From(0, 35).To(50, 35));
            throw failure;
        }));

        Assert.Same(failure, thrown);
        Assert.Throws<InvalidOperationException>(() => captured!.Context);
        Assert.Single(context.Pages);
        using var reference = new SkiaRenderingContext();
        reference.BeginPage(setup);
        reference.PushClip(outer, Unit.Zero);
        reference.DrawRectangle(large, null, new BrushStyle(Color.Red));
        reference.PopClip();
        reference.DrawLine(new Point(0.Mm(), 35.Mm()), new Point(50.Mm(), 35.Mm()), PenStyle.Default);
        reference.EndPage();
        Assert.Equal(reference.GetPagePng(0), context.GetPagePng(0));

        context.DrawPage(setup, page => page.Text("Next page", text => text.Size(30, 10)));
        Assert.Equal(2, context.Pages.Count);
    }
}
