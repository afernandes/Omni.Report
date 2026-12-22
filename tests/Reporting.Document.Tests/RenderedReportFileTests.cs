using Reporting.Tests;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Styling;
using Xunit;

namespace Reporting.Document.Tests;

public sealed class RenderedReportFileTests
{
    private static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "receipt-v4.repdoc");

    [Fact]
    public void Save_TransientLayoutMetadata_KeepsPortablePageContract()
    {
        var cell = new DrawTextPrimitive
        {
            Text = "12.50",
            SemanticValue = 12.50m,
            Style = TextStyle.Default,
            RowRole = Reporting.Layout.Tabular.RowKind.Subtotal,
            ValueFormat = "N2",
            ValueCultureName = "en-US"
        };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([cell]));
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Orders", new([page])), stream);
        stream.Position = 0;
        var loaded = RenderedReportFile.Load(stream);
        var item = Assert.IsType<DrawTextPrimitive>(Assert.Single(Assert.Single(loaded.Pages).Primitives));
        Assert.Equal(12.50m, item.SemanticValue);
        Assert.Null(item.RowRole);
        Assert.Null(item.ValueFormat);
        Assert.Null(item.ValueCultureName);
    }

    [Fact]
    public void Load_ReferenceDocument_ReplaysContinuousPaperAtContentHeight()
    {
        var report = RenderedReportFile.Load(Fixture);
        Assert.Equal("Receipt", report.Name);
        Assert.True(Assert.Single(report.Pages).PageSetup.IsContinuous);
        using var target = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        RenderedReportPlayer.Play(report, target);
        Assert.Equal(new Unit(120), Assert.Single(target.Pages).PageSetup.PageHeight);
    }

    [Fact]
    public void Save_MultiplePhysicalPages_PreservesDrawingWithoutInvokingCallbackAgain()
    {
        int calls = 0;
        var bounds = new Rectangle(1.Mm(), 2.Mm(), 3.Mm(), 4.Mm());
        var pen = new PenStyle(Color.Red, 1.Pt());
        var fill = new BrushStyle(Color.Blue);
        var setup = PhysicalPageSetup.A4Portrait with
        {
            Orientation = Orientation.Landscape,
            Watermark = new PageWatermark { Text = new WatermarkText("Copy") }
        };
        using var stream = new MemoryStream();
        RenderedReport original;
        using (var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer()))
        {
            recorder.BeginPage(setup);
            recorder.PushClip(bounds, 1.Mm());
            recorder.PushClip(bounds, Unit.Zero);
            recorder.DrawPath(path =>
            {
                calls++;
                path.MoveTo(Point.Origin).LineTo(new Point(bounds.X, bounds.Y)).Arc(bounds, 0, 90).Close();
            }, pen, fill);
            recorder.DrawText("Receipt", bounds, TextStyle.Default);
            recorder.DrawLine(Point.Origin, new Point(bounds.X, bounds.Y), pen);
            recorder.EndPage();
            recorder.BeginPage(PhysicalPageSetup.A4Portrait);
            recorder.DrawImage([1, 2, 3], bounds);
            recorder.DrawRectangle(bounds, pen, fill);
            recorder.DrawEllipse(bounds, pen, fill);
            original = recorder.ToRenderedReport() with { Diagnostics = new([new PaginationDiagnostic("D1", "Page", "Test")]) };
            RenderedReportFile.Save(original, stream);
        }

        stream.Position = 0;
        var loaded = RenderedReportFile.Load(stream, (int)stream.Length);
        Assert.True(stream.CanRead);
        Assert.Equal(original, loaded);
        using var target = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        RenderedReportPlayer.Play(loaded, target);
        Assert.Equal(original.Pages, target.ToRenderedReport().Pages);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Load_SemanticValuesAndSections_PreservesDecimalAndBookmark()
    {
        var text = new DrawTextPrimitive
        {
            Text = "2.50",
            Style = TextStyle.Default,
            SemanticValue = 2.50m,
            BookmarkId = "bm-sale",
            DocMapLabel = "Sale"
        };
        var polygon = new DrawPolygonPrimitive { Points = new([Point.Origin, new Point(1.Mm(), 1.Mm())]) };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([text, polygon]));
        var report = new RenderedReport("Sales", new([page]));
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        var restored = RenderedReportFile.Load(stream);
        Assert.Equal(report, restored);
        Assert.Equal("Sale", Assert.Single(restored.GetSections()).Label);
    }

    [Fact]
    public void Load_ExecutableFormula_RejectsDocument()
    {

        var text = new DrawTextPrimitive { Text = "Total", Style = TextStyle.Default };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([text]));
        using var source = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Sales", new([page])), source);
        using var stream = PackageMutation.Rewrite(source,
            entries => entries["pages/000000.json"]["primitives"]![0]!["spreadsheetFormula"] = "1+1");
        Assert.Contains("formula", Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(stream)).Message);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("version")]
    [InlineData("pageCount")]
    [InlineData("pageNumber")]
    [InlineData("primitive")]
    [InlineData("width")]
    [InlineData("unexpected")]
    [InlineData("diagnostics")]
    public void Load_InvalidDocument_RejectsInput(string field)
    {
        using var source = File.OpenRead(Fixture);
        using var stream = PackageMutation.Rewrite(source, entries =>
        {
            var manifest = entries["manifest.json"];
            var page = entries["pages/000000.json"];
            switch (field)
            {
                case "format": manifest[field] = "Other"; break;
                case "version": manifest[field] = 2; break;
                case "pageCount": manifest[field] = 0; break;
                case "pageNumber": page[field] = 0; break;
                case "primitive": page["primitives"]![0]!["$type"] = 700; break;
                case "width": page["pageSetup"]!["paper"]!["width"]!["mils"] = -1; break;
                case "unexpected": manifest[field] = true; break;
                case "diagnostics": manifest[field]!.AsArray().Add((System.Text.Json.Nodes.JsonNode?)null); break;
            }
        });
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(stream));
    }

    [Fact]
    public void Load_TruncatedOrOverLimit_RejectsInput()
    {
        using var stream = new MemoryStream(File.ReadAllBytes(Fixture));
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(stream, 16));
        Assert.Equal(0, stream.Position);
        stream.Position = 0;
        stream.SetLength(stream.Length / 2);
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(stream));
    }

    [Fact]
    public void Save_InvalidReplacement_PreservesExistingFile()
    {
        string path = Path.GetTempFileName();
        try
        {
            var report = RenderedReportFile.Load(Fixture);
            RenderedReportFile.Save(report, path);
            var invalid = report.Pages[0] with { PageNumber = -1 };
            Assert.Throws<InvalidDataException>(() => RenderedReportFile.Save(report with { Pages = new([invalid]) }, path));
            Assert.Equal(report, RenderedReportFile.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
