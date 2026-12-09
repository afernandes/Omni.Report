using Bunit;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public void Render_DefaultFormat_ExposesEscapedTextAndIsolatesClipReferencesBetweenViewers()
    {
        var bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(80), Unit.FromMm(10));
        var text = new DrawTextPrimitive
        {
            Text = "North <retail> & São Paulo",
            Style = TextStyle.Default,
            Bounds = bounds,
            ClipBounds = bounds with { Width = Unit.FromMm(60) }
        };
        var report = new RenderedReport("Regions", new([new RenderedPage(1, PageSetup.A4Portrait, new([text]))]));
        var first = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        var second = Render<ReportViewer>(p => p.Add(v => v.Report, report));

        Assert.Equal(text.Text, first.Find(".page-svg svg text").TextContent);
        Assert.Empty(first.FindAll(".page-svg retail, img.page-image"));
        var firstId = first.Find(".page-svg [id]").Id;
        var secondId = second.Find(".page-svg [id]").Id;
        Assert.NotEqual(firstId, secondId);
        Assert.Contains($"url(#{firstId})", first.Find(".page-svg [clip-path]").GetAttribute("clip-path"));
        Assert.Contains($"url(#{secondId})", second.Find(".page-svg [clip-path]").GetAttribute("clip-path"));
    }

    [Fact]
    public void ChangeFormat_CurrentDocument_PreservesPageAndZoomInBothDirections()
    {
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(3)));
        viewer.Find(".page-input").Change("2");
        viewer.Find(".zoom-select").Change("150");
        var sizing = viewer.Find(".page-wrap").GetAttribute("style")!.Split(';')[0];

        viewer.Render(p => p.Add(v => v.Options, new ReportViewerOptions { PageFormat = ReportViewerPageFormat.Png }));
        Assert.StartsWith("data:image/png;base64,", viewer.Find("img.page-image").GetAttribute("src"));
        Assert.Equal("Page 2 of 3", viewer.Find("img.page-image").GetAttribute("alt"));
        Assert.StartsWith(sizing, viewer.Find(".page-wrap").GetAttribute("style"));

        viewer.Render(p => p.Add(v => v.Options, ReportViewerOptions.Default));
        Assert.Single(viewer.FindAll(".page-svg svg"));
        Assert.Empty(viewer.FindAll("img.page-image"));
        Assert.Equal("Page 2 of 3", viewer.Find(".page-svg").GetAttribute("aria-label"));
        Assert.StartsWith(sizing, viewer.Find(".page-wrap").GetAttribute("style"));
    }
}
