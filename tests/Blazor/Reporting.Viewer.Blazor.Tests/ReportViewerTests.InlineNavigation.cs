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
    public async Task Navigate_InlineActions_HonorHostAndOverrideParentOnlyInsideSpan()
    {
        var source = ReportBuilder.Create("Orders")
            .DataSource("Orders", new[] { new { Id = 42 } })
            .DetailDataSet("Orders")
            .Detail(d => d.Height(12).Text(t => t
                .Literal("Home", r => r.Bookmark("orders"))
                .Literal("Blocked", r => r.Action(ElementAction.ToUrl("javascript:void(0)")))
                .Literal("Help", r => r.Action(ElementAction.ToUrl("https://example.org/help")))
                .Literal("Back", r => r.Action(ElementAction.ToBookmark("orders")))
                .Literal("Details", r => r.Action(ElementAction.ToDrillthrough("Order",
                    new DrillthroughParameter("Id", "Fields.Id")))))
                .At(0, 0).Size(120, 12).Hyperlink("https://example.org"))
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
