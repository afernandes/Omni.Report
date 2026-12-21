using System.Diagnostics;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Rendering;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task Search_RepeatedWordInsideRotatedContainer_MovesHighlightBetweenFragments()
    {
        var report = await ReportBuilder.Create("Stock")
            .Detail(d => d.Height(80).Rectangle(c => c.Text(t => t
                .Literal("Box ", r => r.Bold()).Literal("Box", r => r.Italic()))
                .Bounds(2, 3, 60, 12)).Bounds(0, 0, 30, 70).Angle(90)).Build().PaginateAsync();
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream, new RepDocLimits { MaxMaterializedBytes = 1 });
        var viewer = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, package));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("Box");
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        var first = viewer.Find(".search-block.active").GetAttribute("style");
        viewer.Find(".next-hit").Click();
        var second = viewer.Find(".search-block.active").GetAttribute("style");
        Assert.NotEqual(first, second);
        Assert.Equal(viewer.Find(".search-region").GetAttribute("style"), second);
    }

    [Theory]
    [InlineData(ReportViewerPageFormat.Svg)]
    [InlineData(ReportViewerPageFormat.Png)]
    public async Task Search_RotatedLabels_PreservesLinksAndFindsVerticalCode(ReportViewerPageFormat format)
    {
        var report = await Sample36_RotatedLabels.Build(4).PaginateAsync();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = format }));
        Assert.Equal(4, viewer.FindAll("a.inline-link[href='https://example.org/catalog']").Count);
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("SKU-000002");
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Single(viewer.FindAll(".search-hit"));
        var match = Assert.Single(new ReportTextSearch("SKU-000002").Find(report).SelectMany(b => b.Matches));
        var text = Assert.IsType<DrawTextPrimitive>(report.Pages[0].Primitives[match.PrimitiveIndex]);
        Assert.Equal(90, text.Style.Angle);
        Assert.Equal(text.Bounds, match.Bounds);
    }

    [Theory]
    [InlineData(ReportViewerPageFormat.Svg)]
    [InlineData(ReportViewerPageFormat.Png)]
    public async Task Search_PartialTextAcrossStyles_MapsOneMatchToBothFragments(ReportViewerPageFormat format)
    {
        var report = await ReportBuilder.Create("Invoice")
            .Detail(d => d.Height(10).Text(t => t.Literal("North", r => r.Bold()).Literal("wind", r => r.Italic()))
                .At(0, 0).Size(90, 10)).Build().PaginateAsync();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = format }));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("orthwi");
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Single(viewer.FindAll(".search-hit"));
        var parts = viewer.FindAll(".search-fragment");
        Assert.Equal(2, parts.Count);
        Assert.Equal("orth", parts[0].GetAttribute("data-found"));
        Assert.Equal("1", parts[0].GetAttribute("data-start"));
        Assert.Equal("wi", parts[1].GetAttribute("data-found"));
    }

    private static RenderedReport SearchDocument(string text, int count = 1)
    {
        var pages = Enumerable.Range(1, count)
            .Select(i => new RenderedPage(i, PhysicalPageSetup.A4Portrait, new([]))).ToArray();
        pages[^1] = pages[^1] with
        {
            Primitives = new([new DrawTextPrimitive
            {
                Text = text,
                Style = TextStyle.Default,
                Bounds = new Rectangle(10.Mm(), 20.Mm(), 100.Mm(), 8.Mm())
            }])
        };
        return new RenderedReport("Register", new(pages));
    }

    [Theory]
    [InlineData(ReportViewerPageFormat.Svg)]
    [InlineData(ReportViewerPageFormat.Png)]
    public async Task Search_LastPage_RendersOnlyOriginAndDestination(ReportViewerPageFormat format)
    {
        var report = SearchDocument("Invoice INV-123, INV-123", 987);
        int renders = 0;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "OmniReport",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = activity =>
            {
                if (activity.OperationName == "report.render") Interlocked.Increment(ref renders);
            }
        };
        ActivitySource.AddActivityListener(listener);
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = format }));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("INV-123");
        Assert.Empty(viewer.FindAll(".search-hit"));
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Equal("987", viewer.Find(".page-input").GetAttribute("value"));
        Assert.Equal(2, viewer.FindAll(".search-hit").Count);
        Assert.Single(viewer.FindAll(".search-block.active"));
        Assert.Equal(format == ReportViewerPageFormat.Svg, viewer.FindAll(".search-fragment").Any());
        viewer.Find(".previous-hit").Click();
        Assert.Contains("2 of 2", viewer.Find(".search-nav").TextContent);
        viewer.Find(".next-hit").Click();
        Assert.Contains("1 of 2", viewer.Find(".search-nav").TextContent);
        viewer.Find(".return-search").Click();
        Assert.Equal("1", viewer.Find(".page-input").GetAttribute("value"));
        Assert.Empty(viewer.FindAll(".report-search"));
        Assert.Equal(2, renders);
    }

    [Fact]
    public async Task Search_PreparedReport_JumpsAcrossWindowsAndClearsOnReplacement()
    {
        var sample = Sample22_DispatchRegister.Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources
        });
        var viewer = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, prepared));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("ds-");
        viewer.Find(".search-options input").Change(true);
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Contains("No matches", viewer.Find(".search-nav").TextContent);
        viewer.Find(".search-options input").Change(false);
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Equal(50, viewer.FindAll(".search-hit").Count);
        viewer.Find(".search-window").Click();
        Assert.Equal("51", viewer.Find(".page-input").GetAttribute("value"));
        viewer.Render(p => p.Add(v => v.PreparedReport, null).Add(v => v.Report, SearchDocument("Other")));
        Assert.Empty(viewer.FindAll(".report-search"));
        Assert.Empty(viewer.FindAll(".search-block"));
    }

    [Fact]
    public async Task Search_ResultLimit_ResumesInsideSamePrimitive()
    {
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument(new string('X', 1001))));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("X");
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Contains("1 of 1000+", viewer.Find(".search-nav").TextContent);
        await viewer.Find(".continue-search").ClickAsync(new MouseEventArgs());
        Assert.Contains("1001 of 1001", viewer.Find(".search-nav").TextContent);
        Assert.Single(viewer.FindAll(".search-hit"));
        viewer.Find(".close-search").Click();
        Assert.Empty(viewer.FindAll(".search-block"));
    }

    [Fact]
    public async Task GoBack_ActiveSearch_RestoresParentResultsAndSelection()
    {
        var report = await Sample25_InteractiveSales.BuildSummary().PaginateAsync();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.OpenDetailAsync, (target, token) =>
                PrepareSalesAsync(Sample25_InteractiveSales.BuildDetail(), target.Parameters, token)));
        var term = report.Pages[0].Primitives.OfType<DrawTextPrimitive>().First(t => !string.IsNullOrWhiteSpace(t.Text)).Text;
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input(term);
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Single(viewer.FindAll(".search-block.active"));
        await viewer.Find(".detail-cell").ClickAsync(new MouseEventArgs());
        Assert.Empty(viewer.FindAll(".report-search"));
        await viewer.Find(".detail-navigation button").ClickAsync(new MouseEventArgs());
        Assert.Equal(term.Trim(), viewer.Find(".search-hit[aria-current=true] mark").TextContent);
        Assert.Single(viewer.FindAll(".search-block.active"));
    }

    [Fact]
    public async Task Print_SearchHighlightActive_LeavesPdfPageUnchanged()
    {
        var module = JSInterop.SetupModule(PrintModule);
        var pages = new List<byte[]>();
        module.SetupVoid("printPdf", call =>
        {
            using var received = new MemoryStream();
            ((DotNetStreamReference)call.Arguments[0]!).Stream.CopyTo(received);
            using var pdf = PdfDocument.Open(received.ToArray());
            var first = pdf.GetPage(1);
            Assert.Contains("Invoice", first.Text);
            pages.Add(first.Operations.SelectMany(op =>
            {
                using var stream = new MemoryStream();
                op.Write(stream);
                return stream.ToArray();
            }).ToArray());
            return true;
        }).SetVoidResult();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("Invoice")));
        await viewer.Find(PrintButton).ClickAsync(new MouseEventArgs());
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("Invoice");
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        Assert.Single(viewer.FindAll(".search-block.active"));
        await viewer.Find(PrintButton).ClickAsync(new MouseEventArgs());
        Assert.Equal(2, pages.Count);
        Assert.Equal(pages[0], pages[1]);
    }

    [Fact]
    public async Task Search_SourceReplacedBeforeScanCompletes_DiscardsPendingResults()
    {
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("Old", 1000)));
        var second = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("Other")));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("Old");
        await viewer.InvokeAsync(async () =>
        {
            var pending = viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
            Assert.False(pending.IsCompleted);
            viewer.Render(p => p.Add(v => v.Report, SearchDocument("Replacement")));
            await pending;
        });
        Assert.Empty(viewer.FindAll(".report-search"));
        Assert.Empty(second.FindAll(".report-search"));
        Assert.Contains("Replacement", viewer.Find(".page-svg").TextContent);
        Assert.Equal("1", viewer.Find(".page-input").GetAttribute("value"));
    }

    [Fact]
    public void Search_DisabledByHost_HidesEntryPoint()
    {
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, SearchDocument("Dispatch"))
            .Add(v => v.Options, new ReportViewerOptions { ShowSearch = false }));
        Assert.Empty(viewer.FindAll(".search-trigger"));
    }
}
