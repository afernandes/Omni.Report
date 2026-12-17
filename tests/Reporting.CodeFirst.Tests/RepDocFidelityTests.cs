using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Samples.CodeFirst.Reports.RichText;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class RepDocFidelityTests
{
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
