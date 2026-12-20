using Reporting.Layout;
using Reporting.Paper;
using System.IO.Compression;
using Reporting.Layout.Primitives;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Samples.CodeFirst.Reports.RichText;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class RepDocFidelityTests
{
    [Fact]
    public async Task OpenPackage_DynamicInvoice_ReplaysIdenticalPixelsForEveryCopy()
    {
        var report = await Sample26_WatermarkedInvoice.BuildCopies().PaginateAsync();
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        Assert.Equal(5, package.PageCount);
        for (int i = 0; i < report.PageCount; i++)
        {
            var page = package.GetPage(i);
            Assert.Equal(report.Pages[i].PageSetup.Watermark, page.PageSetup.Watermark);
            Assert.True(Pixels(report.Pages[i]).AsSpan().SequenceEqual(Pixels(page)));
        }
    }

    [Fact]
    public void ToRenderedReport_CompletedCanvas_ResolvesOnceAndSharesEmbeddedImage()
    {
        using var surface = new SkiaRenderingContext();
        using var canvas = new RecordingRenderingContext(surface);
        for (int i = 0; i < 5; i++)
        {
            canvas.BeginPage(PhysicalPageSetup.A4Portrait);
        }
        int calls = 0;
        var original = canvas.ToRenderedReport("Copy", (number, count) =>
        {
            calls++;
            Assert.Equal(5, count);
            return WatermarkPages.Last.Matches(number, count) ? null : Sample26_WatermarkedInvoice.Watermark;
        });
        Assert.All(canvas.Pages, p => Assert.Null(p.PageSetup.Watermark));
        using var stream = new MemoryStream();
        RenderedReportFile.Save(original, stream);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            Assert.Single(archive.Entries, entry => entry.FullName.StartsWith("wm/", StringComparison.Ordinal));
        }
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        Assert.Null(package.GetPage(4).PageSetup.Watermark);
        Assert.Equal(Pixels(original.Pages[3]), Pixels(package.GetPage(3)));
        Assert.Equal(original.Pages, package.Materialize().Pages);
        Assert.Equal(5, calls);
    }

    [Fact]
    public void CanMaterialize_RepeatedResource_ChargesImageOnceAndEnforcesPageBudget()
    {
        using var surface = new SkiaRenderingContext();
        using var canvas = new RecordingRenderingContext(surface);
        var data = new byte[16384];
        var setup = PhysicalPageSetup.A4Portrait with
        {
            Watermark = new PageWatermark { Image = new WatermarkImage(data) }
        };
        for (int i = 0; i < 10; i++) canvas.BeginPage(setup);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(canvas.ToRenderedReport(), stream);
        var limits = new RepDocLimits { MaxMaterializedBytes = 40000 };
        stream.Position = 0;
        using (var package = RenderedReportFile.OpenPackage(stream, limits))
        {
            Assert.True(package.CanMaterialize(0, 10));
            Assert.Equal(10, package.Materialize().PageCount);
        }
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(stream,
            limits with { MaxPageBytes = data.Length }));
    }

    [Fact]
    public void GetPage_DamagedSharedImage_RejectsOnlyReferencingPages()
    {
        using var surface = new SkiaRenderingContext();
        using var canvas = new RecordingRenderingContext(surface);
        canvas.BeginPage(PhysicalPageSetup.A4Portrait);
        canvas.BeginPage(PhysicalPageSetup.A4Portrait);
        var original = canvas.ToRenderedReport("Document", (n, _) => n == 1 ? Sample26_WatermarkedInvoice.Watermark : null);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(original, stream);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = Assert.Single(archive.Entries, e => e.FullName.StartsWith("wm/", StringComparison.Ordinal));
            using var image = entry.Open();
            image.WriteByte(0);
        }
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        Assert.Equal(2, package.GetPage(1).PageNumber);
        Assert.Throws<InvalidDataException>(() => package.GetPage(0));
    }

    [Theory]
    [InlineData("32")]
    [InlineData("32-canvas")]
    [InlineData("33")]
    [InlineData("34")]
    public async Task OpenPackage_RichTextSamples_PreservePixelsFragmentsAndNavigation(string sample)
    {
        using var surface = new SkiaRenderingContext();
        RenderedReport original;
        if (sample == "32-canvas")
        {
            original = Sample32_RichReceipt.Record(surface);
        }
        else
        {
            var report = RichTextExample.All.Single(example => example.Number == sample).Build();
            original = await new ReportPaginator().PaginateAsync(new PaginationRequest
            {
                Definition = report.Definition,
                DataSources = report.DataSources,
                Measurer = surface
            });
        }

        using var stream = new MemoryStream();
        RenderedReportFile.Save(original, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream, new RepDocLimits { MaxMaterializedBytes = 1 });
        Assert.Equal(original.PageCount, package.PageCount);
        Assert.Equal(original.GetSections(), package.Sections);
        Assert.Throws<InvalidDataException>(() => package.Materialize());
        int fragments = 0;
        for (int i = package.PageCount - 1; i >= 0; i--)
        {
            var before = original.Pages[i];
            var after = package.GetPage(i);
            Assert.Equal(before.PageNumber, after.PageNumber);
            Assert.Equal(before.PageSetup.PageWidth, after.PageSetup.PageWidth);
            Assert.Equal(before.PageSetup.PageHeight, after.PageSetup.PageHeight);
            var expected = before.Primitives.OfType<DrawTextPrimitive>().ToArray();
            var actual = after.Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal(expected.Length, actual.Length);
            for (int j = 0; j < expected.Length; j++)
            {
                var text = expected[j];
                var restored = actual[j];
                Assert.Equal(text.Text, restored.Text);
                Assert.Equal(text.Bounds, restored.Bounds);
                Assert.Equal(text.Lines, restored.Lines);
                fragments += restored.Lines.Sum(line => line.Fragments.Count);
                Assert.Equal(text.Navigation.Count, restored.Navigation.Count);
                for (int k = 0; k < text.Navigation.Count; k++)
                {
                    var left = text.Navigation[k];
                    var right = restored.Navigation[k];
                    Assert.Equal(left with { Drillthrough = null }, right with { Drillthrough = null });
                    Assert.Equal(left.Drillthrough?.ReportName, right.Drillthrough?.ReportName);
                    Assert.Equal(left.Drillthrough?.Parameters, right.Drillthrough?.Parameters);
                }
            }
            Assert.Equal(Pixels(before), Pixels(after));
        }
        Assert.True(fragments > 1);
    }

    private static byte[] Pixels(RenderedPage page)
    {
        using var surface = new SkiaRenderingContext();
        RenderedReportPlayer.PlayPage(page, surface);
        using var bitmap = SkiaSharp.SKBitmap.Decode(surface.GetPagePng(0));
        return bitmap.Bytes;
    }
}
