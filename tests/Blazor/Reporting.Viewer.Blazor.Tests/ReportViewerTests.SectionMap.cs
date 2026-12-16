using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task GetSections_NestedGroupsAndReprints_PreservesEachOccurrenceOnceAcrossStorageFormats()
    {
        var sample = Sample31_StoreDirectory.Build();
        var report = await sample.PaginateAsync();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources
        });
        var sections = report.GetSections();
        Assert.Equal(14, sections.Count);
        Assert.Equal(14, sections.Select(s => s.OccurrenceId).Distinct().Count());
        Assert.Equal(new[] { "East", "West" }, sections.Where(s => s.ParentOccurrenceId is null).Select(s => s.Label));
        Assert.Equal(new[] { "East", "Central", "Books", "Games", "Park", "Books", "Games" },
            sections.Take(7).Select(s => s.Label));
        Assert.Equal(sections[0].OccurrenceId, sections[1].ParentOccurrenceId);
        Assert.Equal(sections[7].OccurrenceId, sections[8].ParentOccurrenceId);
        Assert.Equal(sections[8].OccurrenceId, sections[9].ParentOccurrenceId);
        Assert.True(sections[8].PageIndex > sections[1].PageIndex);
        Assert.True(report.Pages.SelectMany(page => page.Primitives)
            .Count(p => p.DocMapLabel == "East") > 1);
        Assert.Equal(sections.ToArray(), prepared.Sections.ToArray());
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        Assert.Equal(sections.ToArray(), RenderedReportFile.Load(file).GetSections().ToArray());
    }

    [Fact]
    public async Task Navigate_NestedMap_KeepsSearchAndExpandsTheActivePath()
    {
        var report = await Sample31_StoreDirectory.Build().PaginateAsync();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        Assert.Empty(viewer.FindAll(".section-select"));
        viewer.Find(".search-trigger").Click();
        viewer.Find(".search-query input").Input("Books");
        await viewer.Find(".run-search").ClickAsync(new MouseEventArgs());
        viewer.Find(".sections-tab").Click();
        Assert.Equal(14, viewer.FindAll(".section-link").Count);
        Assert.Equal("2", viewer.Find(".section-row.current").GetAttribute("data-index"));
        viewer.Find(".branch-toggle").Click();
        Assert.Equal(8, viewer.FindAll(".section-link").Count);
        viewer.Find("[data-index='9'] .section-link").Click();
        Assert.Equal("Books", viewer.Find(".section-target").GetAttribute("aria-label"));
        Assert.Equal("9", viewer.Find(".section-row.current").GetAttribute("data-index"));
        Assert.Equal((report.GetSections()[9].PageIndex + 1).ToString(), viewer.Find(".page-input").GetAttribute("value"));
        viewer.Find(".navigation-modes button:first-child").Click();
        Assert.NotEmpty(viewer.FindAll(".search-hit"));
        viewer.Find(".map-trigger").Click();
        viewer.Find(".page-input").Change("2");
        Assert.Single(viewer.FindAll(".section-link[aria-current=location]"));
        viewer.Render(p => p.Add(v => v.Report, SearchDocument("Empty map")));
        Assert.Empty(viewer.FindAll(".map-trigger"));
        Assert.Empty(viewer.FindAll(".section-map"));
    }

    [Fact]
    public void Navigate_FlatSamePageTargets_UsesCoordinatesAndNeverInfersHierarchyFromLabels()
    {
        var first = new DrawRectanglePrimitive { BookmarkId = "bm-A", DocMapLabel = "Region / Store" };
        var second = first with { BookmarkId = "bm-B", Bounds = new Rectangle(5.Mm(), 60.Mm(), 1.Mm(), 1.Mm()) };
        var report = new RenderedReport("Flat", new([new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([first, second]))]));
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { ShowSearch = false }));
        viewer.Find(".map-trigger").Click();
        Assert.Empty(viewer.FindAll(".branch-toggle"));
        Assert.Empty(viewer.FindAll(".search-trigger"));
        var origin = viewer.Find(".section-target").GetAttribute("style");
        viewer.FindAll(".section-link")[1].Click();
        Assert.NotEqual(origin, viewer.Find(".section-target").GetAttribute("style"));
        Assert.Equal("1", viewer.Find(".page-input").GetAttribute("value"));
    }

    [Fact]
    public async Task GetSections_UnnamedLevelAndRepeatedDetailLabels_AttachesToNearestNamedGroup()
    {
        var report = ReportBuilder.Create("Branches")
            .DataSource("Items", new[]
            {
                new { Region = "North", Store = "Park" },
                new { Region = "North", Store = "Central" },
                new { Region = "South", Store = "Central" }
            })
            .DetailDataSet("Items")
            .Group("Region", "Fields.Region", g => g.Header(h => h.Height(8)
                .Text("{Fields.Region}").At(0, 0).Size(120, 7).DocumentMapLabel("{Fields.Region}")))
            .Group("Store", "Fields.Store", g => g.Header(h => h.Height(8)
                .Text("{Fields.Store}").At(0, 0).Size(120, 7)))
            .Detail(d => d.Height(8).Label("Offers").At(0, 0).Size(120, 7).Bookmark("Offers"))
            .Build();
        var sections = (await report.PaginateAsync()).GetSections();
        Assert.Equal(new[] { "North", "Offers", "South", "Offers" }, sections.Select(s => s.Label));
        Assert.Equal(sections[0].OccurrenceId, sections[1].ParentOccurrenceId);
        Assert.Equal(sections[2].OccurrenceId, sections[3].ParentOccurrenceId);
    }

    [Fact]
    public void GetSections_InvalidParentsAndDuplicateIds_ProducesAcyclicPhysicalOrder()
    {
        var a = new DrawRectanglePrimitive { BookmarkId = "bm-A", SectionOccurrenceId = 1, ParentSectionOccurrenceId = 2 };
        var b = a with { BookmarkId = "bm-B", SectionOccurrenceId = 2, ParentSectionOccurrenceId = 1 };
        var c = a with { BookmarkId = "bm-C", SectionOccurrenceId = 3, ParentSectionOccurrenceId = 99 };
        var d = a with { BookmarkId = "bm-D", SectionOccurrenceId = 4, ParentSectionOccurrenceId = 4 };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait, new([a, b, c, d, b]));
        var sections = new RenderedReport("Invalid", new([page])).GetSections();
        Assert.Equal(new int?[] { null, 1, null, null }, sections.Select(s => s.ParentOccurrenceId));
    }
}
