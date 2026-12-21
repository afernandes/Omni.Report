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
    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(45)]
    [InlineData(89.9)]
    [InlineData(90)]
    [InlineData(90.1)]
    [InlineData(135)]
    [InlineData(180)]
    [InlineData(225)]
    [InlineData(270)]
    [InlineData(315)]
    [InlineData(359.9)]
    public void Project_OddSizedBox_PreservesCenterAndInvertsAllCorners(double angle)
    {
        var frame = new TextRotation(new Rectangle(new(17), new(33), new(121), new(73)), angle);
        var width = frame.LocalBounds.Width.Mils;
        var height = frame.LocalBounds.Height.Mils;
        var center = frame.Transform.Project(width / 2d, height / 2d);
        Assert.Equal(77.5, center.X, 9);
        Assert.Equal(69.5, center.Y, 9);
        foreach (int x in new[] { 0, width })
        {
            foreach (int y in new[] { 0, height })
            {
                var point = frame.Transform.Project(x, y);
                var local = frame.Transform.Inverse(point.X, point.Y);
                Assert.Equal(x, local.X, 9);
                Assert.Equal(y, local.Y, 9);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void FormattedText_QuarterTurns_ReplaysSamePixelsAsDirectCanvas(int angle)
    {
        var setup = new PageSetup(new PaperSize("Card", 80.Mm(), 80.Mm()));
        using var direct = new SkiaRenderingContext(96);
        using var recorder = new RecordingRenderingContext(direct);
        void Draw(IRenderingContext context) => context.DrawPage(setup, page =>
            page.FormattedText(t => t.At(5, 6).Size(20, 60).Angle(angle)
                .Paragraph(p => p.Literal("Inventory", r => r.Bold()))
                .Paragraph(p => p.ListMarker("1.").Literal("Shelf", r => r.BackgroundColor(Styling.Color.Red)))));
        Draw(direct);
        Draw(recorder);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(recorder.ToRenderedReport(), stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        var page = package.GetPage(0);
        var block = Assert.Single(page.Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal(angle, block.Style.Angle);
        Assert.True(block.Lines.Count >= 2);
        Assert.All(block.Lines.SelectMany(line => line.Fragments), part =>
        {
            Assert.Equal(0, part.Style.Angle);
            var frame = new TextRotation(block.Bounds, angle);
            var mid = frame.Transform.Project(part.Bounds.X.Mils + part.Bounds.Width.Mils / 2d,
                part.Bounds.Y.Mils + part.Bounds.Height.Mils / 2d);
            var rect = QuarterTurn.Project(block.Bounds, angle, part.Bounds);
            Assert.Equal(mid.X, rect.X.Mils + rect.Width.Mils / 2d, 6);
            Assert.Equal(mid.Y, rect.Y.Mils + rect.Height.Mils / 2d, 6);
        });
        using var replay = new SkiaRenderingContext(96);
        RenderedReportPlayer.PlayPage(page, replay);
        Assert.Equal(direct.GetPagePng(0), replay.GetPagePng(0));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task PaginateAsync_RotatedFormattedText_RejectsVariableLayout(bool grow, bool shrink, bool split)
    {
        var report = ReportBuilder.Create("Notes").Detail(b => b.Height(20)
            .Text(t => t.Literal("Heading")).Bounds(0, 0, 25, 10).Angle(180)
            .ElementCanGrow(grow).ElementCanShrink(shrink).ElementCanBreak(split)).Build();
        await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => report.PaginateAsync());
    }

    [Fact]
    public async Task PaginateAsync_FormattedTablixCell_WrapsOnLocalWidthForEachRecord()
    {
        var cell = new FormattedTextBuilder().Literal("Item ", r => r.Bold()).Expression("Fields.Code").Build()
            with
        { Angle = 90 };
        var report = ReportBuilder.Create("Stock")
            .DataSource("Stock", new[] { new { Code = "A123" }, new { Code = "B456" } })
            .ReportHeader(h => h.Height(20)
                .Tablix(t => t.DataSet("Stock").TemplateRows(1, 1,
                    new(0, 0, new Elements.LabelElement { Text = "ID" }),
                    new(1, 0, cell)).RowHeights(8, 55))
                .At(0, 0).Size(12, 20))
            .Detail(d => d.Height(0)).Build();
        var blocks = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives)
            .OfType<DrawTextPrimitive>().Where(block => block.Style.Angle == 90).ToArray();
        Assert.Equal(["Item A123", "Item B456"], blocks.Select(block => block.Text).ToArray());
        Assert.All(blocks, block => Assert.Single(block.Lines));
    }

    [Fact]
    public void PhysicalSize_Diagonal_RoundsOutwardOnBothAxes()
    {
        var style = TextStyle.Default with { Angle = 45 };
        Assert.Equal(new Size(new(142), new(142)), style.PhysicalSize(new Size(new(150), new(50))));
    }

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
    [InlineData(360)]
    [InlineData(double.PositiveInfinity)]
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
    [InlineData(35)]
    public async Task PaginateAsync_RotatedAutoSize_RejectsBeforeReadingRows(int angle)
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
    public void FormattedText_DiagonalAngle_RejectsUnsupportedCanvasStyle()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        Assert.Throws<ArgumentException>(() => recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.FormattedText(t => t.Style(TextStyle.Default with { Angle = 35.5 }).Literal("Notes"))));
    }

    [Fact]
    public async Task PaginateAsync_RotatedStructuredText_ReportsUnsupportedCombination()
    {
        var report = ReportBuilder.Create("Notes").Detail(b => b.Height(20)
            .Text(t => t.Literal("Heading")).Bounds(0, 0, 25, 10).Angle(35.5)).Build();
        var error = await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => report.PaginateAsync());
        Assert.Contains("Formatted text", error.Message);
    }

    [Fact]
    public async Task PaginateAsync_DataBoundAngle_EvaluatesEveryRecordAndRejectsUnsupportedTurns()
    {
        Report Build(params double[] angles) => ReportBuilder.Create("Rows")
            .DataSource("Rows", angles.Select(value => new { Degrees = value }).ToArray()).DetailDataSet("Rows")
            .Detail(b => b.Height(20).Label("Row").Bounds(0, 0, 15, 18).Bind("Angle", "Fields.Degrees"))
            .Build();

        var page = Assert.Single((await Build(0, 90, 180, 270, 90.25).PaginateAsync()).Pages);
        Assert.Equal(new double[] { 0, 90, 180, 270, 90.25 }, page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Style.Angle));
        await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => Build(360).PaginateAsync());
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
    [InlineData(35.5)]
    [InlineData(315)]
    public void DrawText_RotatedBox_ClipsInkRestoresCanvasAndReplaysPixels(double angle)
    {
        using var metrics = new SkiaRenderingContext();
        var style = TextStyle.Default with { Angle = angle };
        var box = new Rectangle(10.Mm(), 10.Mm(), 12.Mm(), 25.Mm());
        var frame = new TextRotation(box, angle);
        const string value = "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z";
        var measured = metrics.Measure(value, TextStyle.Default, frame.LocalBounds.Width);
        Assert.Equal(style.PhysicalSize(measured),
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
