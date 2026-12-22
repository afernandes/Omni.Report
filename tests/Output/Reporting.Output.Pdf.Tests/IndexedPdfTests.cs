using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Tests;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class IndexedPdfTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportAsync_IndexedSelection_ResolvesLinksAndRollHeight(bool subsetFonts)
    {
        using var input = Save();
        using var source = RenderedReportFile.OpenPackage(input, new() { MaxMaterializedBytes = 1 });
        Assert.Throws<InvalidDataException>(() => source.Materialize());
        IReportExporter exporter = new SkiaPdfExporter(new() { SubsetFonts = subsetFonts });
        Assert.IsAssignableFrom<IPageReportExporter>(exporter);
        using var output = new MemoryStream();
        await exporter.ExportAsync(source, output, new PageRange(2, 3));
        Assert.True(output.CanWrite);
        using var pdf = PdfDocument.Open(output.ToArray());
        Assert.Equal("Orders", pdf.Information.Title);
        Assert.Equal(2, pdf.NumberOfPages);
        Assert.Equal("Order 2", pdf.GetPage(1).Text);
        Assert.Equal("Final £", pdf.GetPage(2).Text);
        Assert.Single(pdf.GetPage(1).GetAnnotations());
        Assert.Single(pdf.GetPage(2).GetAnnotations());
        Assert.InRange(Math.Abs(pdf.GetPage(2).Height - 25.Mm().ToPoints()), 0, 0.51);

        using var single = new MemoryStream();
        await exporter.ExportAsync(source, single, PageRange.Single(2));
        using var selected = PdfDocument.Open(single.ToArray());
        Assert.Empty(selected.GetPage(1).GetAnnotations());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportAsync_RepeatedContent_MatchesUncachedPdf(bool subsetFonts)
    {
        using var input = new MemoryStream();
        var page = Page(2);
        RenderedReportFile.Save(new RenderedReport("Repeated", new([Page(1), page,
            page with { PageNumber = 12 }, Page(3)])), input);
        IReportExporter exporter = new SkiaPdfExporter(new()
        {
            SubsetFonts = subsetFonts,
            CreationDate = DateTime.UnixEpoch
        });

        async Task<byte[]> Export(int budget)
        {
            input.Position = 0;
            using var package = RenderedReportFile.OpenPackage(input, new() { MaxPageCacheBytes = budget });
            using var output = new MemoryStream();
            await exporter.ExportAsync(package, output, new PageRange(2, 4));
            return output.ToArray();
        }

        var cached = await Export(1024 * 1024);
        Assert.Equal(await Export(0), cached);
        using var pdf = PdfDocument.Open(cached);
        Assert.Equal(3, pdf.NumberOfPages);
        Assert.Equal("Final £", pdf.GetPage(3).Text);
        Assert.Single(pdf.GetPage(2).GetAnnotations());
    }

    [Fact]
    public async Task ExportAsync_NestedClips_RestrictsLinkAndOmitsHiddenTarget()
    {
        var inner = new Rectangle(8.Mm(), 6.Mm(), 10.Mm(), 20.Mm());
        var label = new DrawTextPrimitive
        {
            Text = "Stock",
            Bounds = new Rectangle(5.Mm(), 5.Mm(), 30.Mm(), 50.Mm()),
            Style = TextStyle.Default with { Angle = 90 },
            LinkTarget = "https://example.org/",
            ClipBounds = new Rectangle(4.Mm(), 4.Mm(), 40.Mm(), 60.Mm()),
            AdditionalClips = new([new CanvasClip(inner, Unit.Zero)])
        };
        var hidden = label with { ClipBounds = Rectangle.Empty, BookmarkId = "bm-hidden" };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([label, hidden]));
        using var input = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Locations", new([page])), input);
        input.Position = 0;
        using var package = RenderedReportFile.OpenPackage(input, new() { MaxMaterializedBytes = 1 });
        Assert.Empty(package.Sections);
        using var output = new MemoryStream();
        IReportExporter exporter = new SkiaPdfExporter();
        await exporter.ExportAsync(package, output);
        using var pdf = PdfDocument.Open(output.ToArray());
        var annotation = Assert.Single(pdf.GetPage(1).GetAnnotations());
        Assert.Equal(inner.Width.ToPoints(), annotation.Rectangle.Width, 2);
        Assert.Equal(inner.Height.ToPoints(), annotation.Rectangle.Height, 2);
    }

    [Fact]
    public async Task ExportAsync_DamagedLastPage_OnlyFailsWhenSelectedAndBeforeWriting()
    {
        using var input = Save();
        using var damaged = PackageMutation.Rewrite(input, entries =>
            entries["pages/000002.json"]["pageNumber"] = 9, updateHashes: false);
        using var source = RenderedReportFile.OpenPackage(damaged);
        using var output = new MemoryStream();
        var exporter = new SkiaPdfExporter();
        await Assert.ThrowsAsync<InvalidDataException>(() => exporter.ExportAsync(source, output));
        Assert.Equal(0, output.Length);
        await exporter.ExportAsync(source, output, PageRange.Single(1));
        using var pdf = PdfDocument.Open(output.ToArray());
        Assert.Equal("Order 1", pdf.GetPage(1).Text);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task ExportPagesAsync_Cancellation_StopsReadingAndLeavesStreamOpen(int cancelAt)
    {
        using var cancellation = new CancellationTokenSource();
        var pages = new TrackingPages(cancelAt, cancellation);
        if (cancelAt == 0) cancellation.Cancel();
        using var output = new MemoryStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SkiaPdfExporter().ExportPagesAsync("Orders", pages, output, cancellation.Token));
        Assert.Equal(cancelAt, pages.Reads.Count);
        Assert.True(output.CanWrite);
        if (cancelAt <= pages.Count) Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportPagesAsync_FontsAndDestinations_ReadsEachPageOncePerPass()
    {
        using var cancellation = new CancellationTokenSource();
        var pages = new TrackingPages(-1, cancellation);
        using var output = new MemoryStream();
        await new SkiaPdfExporter().ExportPagesAsync("Orders", pages, output);
        Assert.Equal([0, 1, 2, 0, 1, 2], pages.Reads);
    }

    internal static RenderedPage Page(int number) => new(number,
        new PhysicalPageSetup(PaperSize.Thermal80, Margins: Thickness.Uniform(5.Mm())),
        new([new DrawTextPrimitive
        {
            Bounds = new(5.Mm(), 10.Mm(), 60.Mm(), 10.Mm()),
            Text = number == 3 ? "Final £" : $"Order {number}",
            Style = TextStyle.Default,
            BookmarkId = $"bm-order{number}",
            LinkTarget = number == 3 ? "#bm-order2" : "#bm-order3"
        }]));

    private static MemoryStream Save()
    {
        var stream = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Orders", new([Page(1), Page(2), Page(3)])), stream);
        stream.Position = 0;
        return stream;
    }
}
