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

public sealed class TextRotationTests
{
    [Fact]
    public async Task PaginateAsync_RotatedLabels_KeepRecordOrderAndPhysicalSlotsAcrossPages()
    {
        var rows = Enumerable.Range(0, 12).Select(i => new { Code = $"ID{i}", Degrees = i % 4 * 90 }).ToArray();
        var report = await ReportBuilder.Create("Labels")
            .Page(p => p.CustomPaper("Labels", 100, 80).Margins(5).Columns(2, spacingMm: 4)
                .Labels(heightMm: 32, rowSpacingMm: 2))
            .DataSource("Labels", rows).DetailDataSet("Labels")
            .Detail(b => b.Height(32).Text("Fields.Code").Bounds(2, 2, 38, 28).Bind("Angle", "Fields.Degrees"))
            .Build().PaginateAsync();

        Assert.Equal(3, report.Pages.Count);
        for (int index = 0; index < rows.Length; index++)
        {
            var labels = report.Pages[index / 4].Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(4, labels.Length);
            var label = labels[index % 4];
            Assert.Equal(rows[index].Code, label.Text);
            Assert.Equal(rows[index].Degrees, label.Style.Angle);
            Assert.Equal(38.Mm(), label.Bounds.Width);
            Assert.Equal(28.Mm(), label.Bounds.Height);
            Assert.InRange(Math.Abs(label.Bounds.X.Mils - (7 + index / 2 % 2 * 47).Mm().Mils), 0, 2);
            Assert.InRange(Math.Abs(label.Bounds.Y.Mils - (7 + index % 2 * 34).Mm().Mils), 0, 2);
        }
    }

    [Theory]
    [InlineData(0, 5, 7, 31, 53)]
    [InlineData(90, 36, 7, 53, 31)]
    [InlineData(180, 36, 60, 31, 53)]
    [InlineData(270, 5, 60, 53, 31)]
    public void TextRotation_OddDimensions_PreservesExactCorners(int angle, int x, int y, int width, int height)
    {
        var frame = new TextRotation(new Rectangle(new(5), new(7), new(31), new(53)), angle);
        Assert.Equal(new Point(new(x), new(y)), frame.Origin);
        Assert.Equal(new Rectangle(Unit.Zero, Unit.Zero, new(width), new(height)), frame.LocalBounds);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(90.4)]
    [InlineData(-90)]
    [InlineData(double.NaN)]
    public void Angle_InvalidTurn_RejectsBothAuthoringPaths(double angle)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextStyle.Default with { Angle = angle });
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportBuilder.Create("Invalid")
            .Detail(b => b.Label("Invalid").Angle(angle)).Build());
    }

    [Theory]
    [InlineData(90)]
    [InlineData(270)]
    public async Task PaginateAsync_VerticalAutoSize_RejectsBeforeReadingRows(int angle)
    {
        bool read = false;
        var rows = Enumerable.Range(0, 3).Select(n => new { Number = n, Read = read = true });
        var report = ReportBuilder.Create("Invalid")
            .DataSource("Rows", rows).DetailDataSet("Rows")
            .Detail(b => b.Height(20).Text("Fields.Number").Bounds(0, 0, 25, 10).Angle(angle).ElementCanGrow())
            .Build();
        var error = await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => report.PaginateAsync());
        Assert.Contains("Angle", error.Message);
        Assert.False(read);
    }

    [Fact]
    public void FormattedText_NonZeroAngle_RejectsUnsupportedCanvasStyle()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        Assert.Throws<ArgumentException>(() => recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.FormattedText(t => t.Style(TextStyle.Default with { Angle = 90 }).Literal("Notes"))));
    }

    [Fact]
    public async Task PaginateAsync_RotatedStructuredText_ReportsUnsupportedCombination()
    {
        var report = ReportBuilder.Create("Notes").Detail(b => b.Height(20)
            .Text(t => t.Literal("Heading")).Bounds(0, 0, 25, 10).Angle(180)).Build();
        var error = await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => report.PaginateAsync());
        Assert.Contains("plain text", error.Message);
    }

    [Fact]
    public async Task PaginateAsync_DataBoundAngle_EvaluatesEveryRecordAndRejectsUnsupportedTurns()
    {
        Report Build(params double[] angles) => ReportBuilder.Create("Rows")
            .DataSource("Rows", angles.Select(value => new { Degrees = value }).ToArray()).DetailDataSet("Rows")
            .Detail(b => b.Height(20).Label("Row").Bounds(0, 0, 15, 18).Bind("Angle", "Fields.Degrees"))
            .Build();

        var page = Assert.Single((await Build(0, 90, 180, 270).PaginateAsync()).Pages);
        Assert.Equal(new double[] { 0, 90, 180, 270 }, page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Style.Angle));
        await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => Build(90.25).PaginateAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaginateAsync_HalfTurn_PreservesAutomaticHeight(bool grow)
    {
        async Task<Unit> Height(double angle)
        {
            var report = ReportBuilder.Create("Sizing").Detail(b => b.Height(40)
                .Text("'Wrapping long text across lines'").Bounds(0, 0, 24, grow ? 1 : 38).Angle(angle)
                .ElementCanGrow(grow).ElementCanShrink(!grow)).Build();
            return Assert.Single((await report.PaginateAsync()).Pages[0].Primitives.OfType<DrawTextPrimitive>()).Bounds.Height;
        }
        var height = await Height(180);
        Assert.Equal(await Height(0), height);
        Assert.True(grow ? height > 1.Mm() : height < 38.Mm());
    }

    [Theory]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void DrawText_RotatedBox_ClipsInkRestoresCanvasAndReplaysPixels(int angle)
    {
        using var metrics = new SkiaRenderingContext();
        var style = TextStyle.Default with { Angle = angle };
        var box = new Rectangle(10.Mm(), 10.Mm(), 12.Mm(), 25.Mm());
        var frame = new TextRotation(box, angle);
        const string value = "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z";
        var measured = metrics.Measure(value, TextStyle.Default, frame.LocalBounds.Width);
        Assert.Equal(angle == 180 ? measured : new Size(measured.Height, measured.Width),
            metrics.Measure(value, style, frame.LocalBounds.Width));
        var setup = new PageSetup(new PaperSize("Card", 50.Mm(), 50.Mm()));
        using var recorder = new RecordingRenderingContext(metrics);
        recorder.DrawPage(setup, page =>
        {
            page.Text(value, t => t.At(box.Location).Size(box.Size).Angle(angle));
            page.Context.DrawText("OK", new Rectangle(30.Mm(), 40.Mm(), 16.Mm(), 8.Mm()), TextStyle.Default);
        });
        var document = recorder.ToRenderedReport();
        using var stream = new MemoryStream();
        RenderedReportFile.Save(document, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        var page = package.GetPage(0);
        Assert.Equal(angle, Assert.IsType<DrawTextPrimitive>(page.Primitives[0]).Style.Angle);
        using var surface = new SkiaRenderingContext(96);
        RenderedReportPlayer.PlayPage(page, surface);
        using var bitmap = SkiaSharp.SKBitmap.Decode(surface.GetPagePng(0));
        int inside = 0, after = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha == 0 || pixel.Red > 200) continue;
                if (x >= 112 && y >= 150)
                {
                    after++;
                }
                else
                {
                    Assert.InRange(x, 37, 84);
                    Assert.InRange(y, 37, 133);
                    inside++;
                }
            }
        }
        Assert.True(inside > 0 && after > 0);
    }
}
