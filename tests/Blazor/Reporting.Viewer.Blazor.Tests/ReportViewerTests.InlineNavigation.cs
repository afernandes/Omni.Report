using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task Navigate_RotatedControls_RespectLinkPolicyAndOpenDetail()
    {
        var source = ReportBuilder.Create("Labels")
            .DataSource("Products", new[] { new { Id = 36 } }).DetailDataSet("Products")
            .Detail(d => d.Height(45)
                .Label("Home").Bounds(0, 0, 15, 40).Angle(90).Bookmark("home")
                .Label("Back").Bounds(20, 0, 15, 40).Angle(270).LinkToBookmark("home")
                .Label("Details").Bounds(40, 0, 15, 40).Angle(90).Drillthrough("Product", new DrillthroughParameter("Id", "Fields.Id"))
                .Label("Blocked").Bounds(60, 0, 15, 40).Angle(270).Hyperlink("https://example.org"))
            .Build();
        var report = await source.PaginateAsync();
        ReportDrillthrough? opened = null;
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.AllowHyperlink, _ => false)
            .Add(v => v.OpenDetailAsync, (target, token) =>
            {
                opened = target;
                return new ReportPaginator().PrepareAsync(new PaginationRequest
                {
                    Definition = source.Definition,
                    DataSources = source.DataSources
                }, cancellationToken: token);
            }));
        Assert.Empty(viewer.FindAll(".inline-link"));
        await viewer.Find(".inline-bookmark").ClickAsync(new MouseEventArgs());
        Assert.Single(viewer.FindAll(".section-target"));
        await viewer.Find("button.detail-cell:not(.inline-bookmark)").ClickAsync(new MouseEventArgs());
        Assert.Equal("Product", opened?.ReportName);
        Assert.Equal(36, opened!.Parameters["Id"]);
    }

    [Theory]
    [InlineData(0, 120, 12)]
    [InlineData(90, 12, 120)]
    [InlineData(180, 120, 12)]
    [InlineData(270, 12, 120)]
    public async Task Navigate_InlineActions_HonorHostAndOverrideParentOnlyInsideSpan(int angle, int width, int height)
    {
        var source = ReportBuilder.Create("Orders")
            .DataSource("Orders", new[] { new { Id = 42 } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(height).Text(t => t
                .Literal("Home", r => r.Bookmark("orders"))
                .Literal("Blocked", r => r.Action(ElementAction.ToUrl("javascript:void(0)")))
                .Literal("Help", r => r.Action(ElementAction.ToUrl("https://example.org/help")))
                .Literal("Back", r => r.Action(ElementAction.ToBookmark("orders")))
                .Literal("Details", r => r.Action(ElementAction.ToDrillthrough("Order",
                    new DrillthroughParameter("Id", "Fields.Id")))))
                .At(0, 0).Size(width, height).Angle(angle).Hyperlink("https://example.org"))
            .Build();
        var report = await source.PaginateAsync();
        var restricted = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.AllowHyperlink, url => url.EndsWith("/help", StringComparison.Ordinal)));
        Assert.Equal("Help", Assert.Single(restricted.FindAll(".inline-link")).GetAttribute("aria-label"));
        Assert.Equal(2, restricted.FindAll(".detail-cell").Count);
        ReportDrillthrough? opened = null;
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.OpenDetailAsync, (target, token) =>
            {
                opened = target;
                return new ReportPaginator().PrepareAsync(new PaginationRequest
                {
                    Definition = source.Definition,
                    DataSources = source.DataSources
                }, cancellationToken: token);
            }));
        Assert.Equal(["Home", "Help"], viewer.FindAll(".inline-link").Select(a => a.GetAttribute("aria-label")!).ToArray());
        await viewer.Find(".inline-bookmark").ClickAsync(new MouseEventArgs());
        Assert.Equal("orders", viewer.Find(".section-target").GetAttribute("aria-label"));
        await viewer.Find("button.detail-cell:not(.inline-bookmark)").ClickAsync(new MouseEventArgs());
        Assert.Equal("Order", opened?.ReportName);
        Assert.Equal(42, opened!.Parameters["Id"]);
        Assert.Single(viewer.FindAll(".detail-navigation"));
        await viewer.Find(".detail-navigation button").ClickAsync(new MouseEventArgs());
        Assert.Empty(viewer.FindAll(".detail-navigation"));
    }
}
