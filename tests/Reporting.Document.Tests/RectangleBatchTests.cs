using System.IO.Compression;
using System.Text.Json.Nodes;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Styling;
using Reporting.Tests;
using Xunit;

namespace Reporting.Document.Tests;

public sealed class RectangleBatchTests
{
    private static DrawRectanglePrimitive Box(int x) => new()
    {
        Bounds = new Rectangle(new Unit(x), new Unit(-4), new Unit(5), new Unit(7)),
        SourceElementId = "item",
        Fill = new BrushStyle(Color.Blue),
        ClipBounds = new Rectangle(Unit.Zero, Unit.Zero, new Unit(100), new Unit(100)),
        ClipCornerRadius = new Unit(2),
        LinkTarget = "https://example.org",
        IsVisual = true
    };

    private static RenderedReport Report(params LayoutPrimitive[] items) =>
        new("Boxes", new([new RenderedPage(1, PhysicalPageSetup.A4Portrait, new(items))]));

    private static MemoryStream Save(RenderedReport report, RepDocLimits? limits = null)
    {
        var stream = new MemoryStream();
        RenderedReportFile.SavePackage(report, stream, limits);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Save_ConsecutiveMatchingRectangles_PreservesOrderClipsAndNavigation()
    {
        var report = Report(Box(-10), Box(0), Box(1) with { Fill = new BrushStyle(Color.Red) },
            Box(2) with { LinkTarget = null }, Box(3) with { ClipBounds = null },
            Box(4) with { SourceElementId = "other" }, Box(5), Box(6), Box(7));
        using var stream = Save(report, new() { MaxRectanglesPerBatch = 2 });
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var page = archive.GetEntry("pages/000000.json")!.Open();
            var values = JsonNode.Parse(page)!["primitives"]!.AsArray();
            Assert.Equal(7, values.Count);
            Assert.Equal(2, values.OfType<JsonArray>().Count());
            Assert.IsType<JsonArray>(values[0]);
            Assert.IsType<JsonArray>(values[5]);
        }
        stream.Position = 0;
        Assert.Equal(report.Pages, RenderedReportFile.Load(stream).Pages);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("truncated")]
    [InlineData("overflow")]
    [InlineData("negative")]
    [InlineData("fraction")]
    [InlineData("type")]
    [InlineData("nested")]
    [InlineData("understated")]
    [InlineData("overstated")]
    [InlineData("missingBounds")]
    [InlineData("empty")]
    public void Load_InvalidBatchWithUpdatedHashes_RejectsContent(string mutation)
    {
        using var source = Save(Report(Box(0), Box(1)));
        using var stream = PackageMutation.Rewrite(source, entries =>
        {
            var batch = entries["pages/000000.json"]["primitives"]![0]!.AsArray();
            var descriptor = entries["index.json"][0]!;
            switch (mutation)
            {
                case "version": entries["manifest.json"]["version"] = 3; break;
                case "truncated": batch.RemoveAt(4); break;
                case "overflow": batch[1] = int.MaxValue; break;
                case "negative": batch[4] = -1; break;
                case "fraction": batch[1] = 1.25; break;
                case "type": batch[0]!["$type"] = 3; break;
                case "nested": batch[1] = new JsonArray(); break;
                case "understated": descriptor["additionalRectangles"] = 0; break;
                case "overstated": descriptor["additionalRectangles"] = 2; break;
                case "missingBounds": batch[0]!.AsObject().Remove("bounds"); break;
                case "empty": batch.Clear(); break;
            }
        });
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(stream));
    }

    [Fact]
    public void GetPage_LogicalBudgets_RejectsOversizedRunsAndPages()
    {
        var report = Report(Box(1), Box(2), Box(3), Box(4) with { Fill = null });
        var limit = new RepDocLimits { MaxPrimitivesPerPage = 3 };
        using var output = new MemoryStream();
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.SavePackage(report, output, limit));
        foreach (var policy in new[] { limit, new RepDocLimits { MaxRectanglesPerBatch = 2 } })
        {
            using var stream = Save(report);
            using var package = RenderedReportFile.OpenPackage(stream, policy);
            Assert.Throws<InvalidDataException>(() => package.GetPage(0));
        }
    }

    [Fact]
    public void Materialize_CompactPage_ChargesExpandedRecordsWithoutBlockingIndexedReads()
    {
        var report = Report(Enumerable.Range(0, 500).Select(i => (LayoutPrimitive)Box(i)).ToArray());
        using var stream = Save(report);
        using var package = RenderedReportFile.OpenPackage(stream, new() { MaxMaterializedBytes = 32000 });
        Assert.True(package.ExpandedBytes < 32000);
        Assert.False(package.CanMaterialize(0, 1));
        Assert.Throws<InvalidDataException>(() => package.Materialize());
        Assert.Throws<OperationCanceledException>(() => package.GetPage(0, new CancellationToken(true)));
        Assert.Equal(report.Pages[0], package.GetPage(0));
    }
}
