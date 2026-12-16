using System.Buffers.Binary;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    private ThumbnailRenderer ConfigureThumbnails()
    {
        var renderer = new ThumbnailRenderer();
        Services.AddSingleton<IPagePreviewRenderer>(renderer);
        var module = JSInterop.SetupModule("./_content/Reporting.Viewer.Blazor/Features/Thumbnails/ViewerThumbnails.razor.js");
        foreach (string command in new[] { "mount", "reveal", "unmount" })
            module.SetupVoid(command, _ => true).SetVoidResult();
        return renderer;
    }

    private static Task WindowAsync(IRenderedComponent<ReportViewer> viewer, int first, int length)
    {
        var list = viewer.FindComponent<ViewerThumbnails>();
        return list.InvokeAsync(() => list.Instance.ShowWindowAsync(first, length));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShowWindow_DirectJumpToPage900_RendersOnlyRequestedPagesAndPreservesReadingCache(bool prepared)
    {
        var renderer = ConfigureThumbnails();
        var sample = Sample22_DispatchRegister.BuildLarge();
        using var document = prepared ? await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources
        }) : null;
        var report = prepared ? null : SearchDocument("End", 1000);
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report).Add(v => v.PreparedReport, document));
        Assert.Empty(renderer.Thumbnails);
        viewer.Find(".pages-trigger").Click();
        await WindowAsync(viewer, 898, 4);
        Assert.Equal(new[] { 899, 900, 901, 902 }, renderer.Thumbnails);
        Assert.Equal(new[] { 1 }, renderer.Previews);
        viewer.Find("[data-page='900'] .thumbnail").Click();
        Assert.Equal("900", viewer.Find(".page-input").GetAttribute("value"));
        Assert.Equal("Page 900", viewer.Find(".thumbnail[aria-current=page]").GetAttribute("aria-label"));
        await WindowAsync(viewer, 900, 4);
        Assert.Equal(6, renderer.Thumbnails.Count);
        viewer.Find(".close-search").Click();
        viewer.Find(".pages-trigger").Click();
        await WindowAsync(viewer, 898, 4);
        Assert.Equal(6, renderer.Thumbnails.Count);
        foreach (int page in new[] { 901, 1, 902, 1 }) viewer.Find(".page-input").Change(page.ToString());
        Assert.Equal(new[] { 1, 900, 901, 902, 1 }, renderer.Previews);
    }

    [Fact]
    public async Task ShowWindow_ObsoleteRequestAndReplacement_CancelsQueuedPagesAndDropsOldImages()
    {
        var renderer = ConfigureThumbnails();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("First", 100)));
        viewer.Find(".pages-trigger").Click();
        var list = viewer.FindComponent<ViewerThumbnails>();
        await list.InvokeAsync(async () =>
        {
            var obsolete = list.Instance.ShowWindowAsync(0, 6);
            await list.Instance.ShowWindowAsync(58, 3);
            await obsolete;
        });
        Assert.Equal(new[] { 59, 60, 61 }, renderer.Thumbnails);
        await list.InvokeAsync(async () =>
        {
            var obsolete = list.Instance.ShowWindowAsync(80, 5);
            viewer.Render(p => p.Add(v => v.Report, SearchDocument("Second", 100)));
            await obsolete;
        });
        Assert.Empty(viewer.FindAll(".page-thumbnails"));
        viewer.Find(".pages-trigger").Click();
        await WindowAsync(viewer, 58, 1);
        Assert.Equal(new[] { 59, 60, 61, 59 }, renderer.Thumbnails);
    }

    [Theory]
    [InlineData(0, 24)]
    [InlineData(1000000, 6)]
    public async Task ShowWindow_CacheAtCapacity_EvictsByCountOrEncodedBytes(int size, int capacity)
    {
        var renderer = ConfigureThumbnails();
        renderer.PayloadSize = size;
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("Limit", 100)));
        viewer.Find(".pages-trigger").Click();
        await WindowAsync(viewer, 0, capacity);
        await WindowAsync(viewer, capacity, 1);
        await WindowAsync(viewer, 1, 1);
        Assert.Equal(capacity + 1, renderer.Thumbnails.Count);
        await WindowAsync(viewer, 0, 1);
        Assert.Equal(capacity + 2, renderer.Thumbnails.Count);
        Assert.Equal(1, renderer.Thumbnails.Last());
    }

    [Fact]
    public async Task ShowWindow_MixedOrientations_PreservesEachPageAspectRatioWithinPixelBounds()
    {
        ConfigureThumbnails();
        var portrait = PhysicalPageSetup.A4Portrait;
        var landscape = portrait with { Orientation = Orientation.Landscape };
        var report = new RenderedReport("Paper", new([
            new RenderedPage(1, portrait, new([])),
            new RenderedPage(2, landscape, new([]))
        ]));
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        viewer.Find(".pages-trigger").Click();
        await WindowAsync(viewer, 0, 2);
        var images = viewer.FindAll(".thumbnail img");
        Assert.Equal(2, images.Count);
        for (int i = 0; i < images.Count; i++)
        {
            var bytes = Convert.FromBase64String(images[i].GetAttribute("src")!.Split(',')[1]);
            int width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
            int height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
            Assert.InRange(width, 1, 321);
            Assert.InRange(height, 1, 249);
            var setup = report.Pages[i].PageSetup;
            var ratio = (double)setup.PageWidth.Mils / setup.PageHeight.Mils;
            Assert.InRange((double)width / height, ratio - 0.01, ratio + 0.01);
        }
    }

    [Fact]
    public async Task ShowWindow_RenderFailure_RetriesOnlyTheFailedPage()
    {
        var renderer = ConfigureThumbnails();
        renderer.Failure = 2;
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("End", 10)));
        viewer.Find(".pages-trigger").Click();
        await WindowAsync(viewer, 0, 3);
        Assert.Equal(2, viewer.FindAll(".thumbnail img").Count);
        renderer.Failure = null;
        viewer.Find(".thumbnail-failure button").Click();
        Assert.Equal(3, viewer.FindAll(".thumbnail img").Count);
        Assert.Equal(new[] { 1, 2, 3, 2 }, renderer.Thumbnails);
        viewer.Render(p => p.Add(v => v.Options, new ReportViewerOptions { ShowThumbnails = false }));
        Assert.Empty(viewer.FindAll(".pages-trigger, .page-thumbnails"));
    }
}
