using Reporting.Common;
using Reporting.Expressions;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class WatermarkPolicyTests
{
    private static readonly NamedWatermark Draft = new("Draft", new PageWatermark { Text = new WatermarkText("DRAFT") });
    private static readonly NamedWatermark Paid = new("Paid", new PageWatermark { Text = new WatermarkText("PAID") });

    private static ReportBuilderRoot Invoice(int rows = 5) => ReportBuilder.Create("Invoice")
        .Page(p => p.CustomPaper("Small", 100, 60).Margins(5).Watermark(Paid.Appearance))
        .DataSource("Lines", Enumerable.Range(1, rows).Select(i => new { Id = i }).ToArray())
        .DetailDataSet("Lines")
        .Detail(b => b.Height(40).Label("Line").At(0, 0).Size(20, 6));

    [Fact]
    public async Task PaginateAsync_EmptySource_DoesNotCreateExtraPagesForRules()
    {
        var plain = await Invoice(0).Build().PaginateAsync();
        var marked = await Invoice(0).Watermarks(m => m.Add(Draft).Apply("Draft", WatermarkPages.Last))
            .Build().PaginateAsync();
        Assert.Equal(plain.Pages.Select(p => p.Primitives), marked.Pages.Select(p => p.Primitives));
        if (marked.PageCount > 0) Assert.Equal(Draft.Appearance, marked.Pages[^1].PageSetup.Watermark);
    }

    [Fact]
    public async Task PaginateAsync_PageRules_PreserveColumnsContinuousPaperGroupsAndEmbeddedContent()
    {
        var child = ReportBuilder.Create("Child").Detail(b => b.Height(8).Label("Child").Bounds(0, 0, 30, 5)).Build();
        var receipt = ReportBuilder.Create("Receipt").Page(p => p.Thermal80().Margins(3))
            .Detail(b => b.Height(30).SubreportInline(child.Definition).At(0, 0).Size(50, 15)).Build();
        var groups = ReportBuilder.Create("Groups")
            .DataSource("Rows", Enumerable.Range(1, 3).Select(id => new { Id = id }).ToArray()).DetailDataSet("Rows")
            .Group("Id", "Fields.Id", _ => { })
            .Detail(b => b.Height(10).Text("Fields.Id").Bounds(0, 0, 40, 6))
            .ReportFooter(b => b.Height(10).Text("Sum(Fields.Id)").Bounds(0, 0, 40, 6)).Build();
        var policy = new WatermarkPolicy
        {
            Marks = EquatableArray.Create<NamedWatermark>(Draft),
            Rules = EquatableArray.Create<WatermarkRule>(new WatermarkRule(WatermarkPages.Last, "Draft"))
        };
        foreach (var source in new[] { Sample27_InventoryLabels.Build(), receipt, groups })
        {
            var baseline = await source.PaginateAsync();
            var selection = source == groups
                ? policy with
                {
                    Rules = EquatableArray<WatermarkRule>.Empty,
                    Groups = EquatableDictionary<string, string>.Empty.SetItem("Id", "Draft")
                }
                : policy;
            var marked = await new Report(source.Definition with { Watermarks = selection }, source.DataSources).PaginateAsync();
            if (source == groups)
            {
                var page = Assert.Single(marked.Pages);
                Assert.Equal(new[] { "1", "2", "3", "6" }, page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text));
            }
            if (source == receipt)
            {
                var page = Assert.Single(marked.Pages);
                Assert.Contains(page.Primitives.OfType<DrawTextPrimitive>(), t => t.Text == "Child");
                Assert.Equal(baseline.Pages[0].ResolvePageSetup(), page.ResolvePageSetup() with { Watermark = null });
            }
            Assert.NotEmpty(marked.Pages);
            Assert.Equal(baseline.Pages.Select(p => p.Primitives), marked.Pages.Select(p => p.Primitives));
            for (int i = 0; i < marked.PageCount; i++)
            {
                var mark = i == marked.PageCount - 1 ? Draft.Appearance : null;
                Assert.Equal(baseline.Pages[i].PageSetup with { Watermark = mark }, marked.Pages[i].PageSetup);
            }
        }
    }

    [Fact]
    public async Task StreamPagesAsync_LastSelector_EmitsBeforeReadingAllRows()
    {
        int read = 0;
        var rows = Enumerable.Range(1, 500).Select(i => new { Id = i, Sequence = ++read });
        var report = ReportBuilder.Create("Copies")
            .DataSource("Rows", rows).DetailDataSet("Rows")
            .Detail(b => b.Height(40).Label("Item").Bounds(0, 0, 30, 5))
            .Watermarks(w => w.Add(Draft).Apply("Draft", WatermarkPages.Last)).Build();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        int pages = 0, marked = 0;
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request, CancellationToken.None))
        {
            if (++pages == 1) Assert.InRange(Volatile.Read(ref read), 1, 499);
            if (page.PageSetup.Watermark is null) continue;
            Assert.Equal(0, marked);
            marked = pages;
        }
        Assert.Equal(500, read);
        Assert.Equal(pages, marked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PaginateAsync_DeferredTotal_ReleasesStorageAfterSuccessOrLimit(bool exceedBudget)
    {
        var report = Invoice().Watermarks(w => w.Add(Draft with { TextExpression = "Page.Total" })
            .Apply("Draft", WatermarkPages.All)).Build();
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var request = new PaginationRequest
            {
                Definition = report.Definition,
                DataSources = report.DataSources,
                WatermarkStorage = new PreparedReportOptions
                {
                    TemporaryDirectory = directory.FullName,
                    MaxStorageBytes = exceedBudget ? 1 : 100000
                }
            };
            var run = new ReportPaginator().PaginateAsync(request);
            if (exceedBudget)
            {
                await Assert.ThrowsAsync<PaginationLimitExceededException>(() => run);
            }
            else
            {
                var result = await run;
                Assert.Equal((await report.PaginateAsync()).Pages, result.Pages);
                Assert.All(result.Pages, p => Assert.Equal("5", p.PageSetup.Watermark!.Text!.Value));
            }
            Assert.Empty(directory.EnumerateFileSystemInfos());
        }
        finally
        {
            directory.Delete();
        }
    }

    [Fact]
    public async Task PaginateAsync_FluentPolicy_PreservesFirstMatchAndSkipsDisabledImage()
    {
        var report = Invoice(3).Watermarks(marks => marks
            .Add(Draft)
            .Add("Paid", Paid.Appearance)
            .Add(new NamedWatermark("Hidden", Draft.Appearance)
            {
                EnabledExpression = "Page.Number < 1",
                ImageKeyExpression = "'Unknown'"
            })
            .Default("Paid")
            .Suppress(WatermarkPages.First)
            .Apply("Hidden", WatermarkPages.Even)
            .Apply("Draft", WatermarkPages.Odd)).Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
        Assert.Null(prepared.GetPage(0).PageSetup.Watermark);
        Assert.Null(prepared.GetPage(1).PageSetup.Watermark);
        Assert.Equal(Draft.Appearance, prepared.GetPage(2).PageSetup.Watermark);
    }

    [Fact]
    public async Task PaginateAsync_SinglePageMatchingBothEnds_UsesFirstRule()
    {
        var report = Invoice(1).Watermarks(marks => marks.Add(Draft)
            .Apply("Draft", WatermarkPages.Last).Suppress(WatermarkPages.First)).Build();
        Assert.Equal(Draft.Appearance, Assert.Single((await report.PaginateAsync()).Pages).PageSetup.Watermark);
    }

    [Fact]
    public async Task PaginateAsync_OverlappingRules_UsesFirstMatchAndExplicitSuppression()
    {
        var report = Invoice().Watermarks(new WatermarkPolicy
        {
            Marks = EquatableArray.Create<NamedWatermark>(Draft),
            Rules = EquatableArray.Create<WatermarkRule>(new WatermarkRule(WatermarkPages.Last, null), new(new WatermarkPages("1,3-5"), "draft"))
        }).Build();
        var pages = (await report.PaginateAsync()).Pages;
        Assert.Equal(new string?[] { "DRAFT", "PAID", "DRAFT", "DRAFT", null },
            pages.Select(p => p.PageSetup.Watermark?.Text?.Value));
        var baseline = await new ReportPaginator().PaginateAsync(new PaginationRequest
        {
            Definition = report.Definition with { Watermarks = null },
            DataSources = report.DataSources
        });
        Assert.Equal(baseline.Pages.Select(p => p.Primitives), pages.Select(p => p.Primitives));
    }

    [Fact]
    public async Task PaginateAsync_DynamicContent_UsesParametersAndFinalPageCount()
    {
        var image = Sample26_WatermarkedInvoice.Watermark.Image!;
        var report = Invoice(2).Parameters(p => p.Add("Logo", defaultValue: "company").Add("Draft", defaultValue: true))
            .Watermarks(new WatermarkPolicy
            {
                Marks = EquatableArray.Create<NamedWatermark>(Draft with
                {
                    EnabledExpression = "Parameters.Draft",
                    TextExpression = "IIf(Page.Number = Page.Total, 'FINAL', 'COPY')",
                    ImageKeyExpression = "Parameters.Logo"
                }),
                Images = EquatableDictionary<string, WatermarkImage>.Empty.SetItem("company", image),
                DefaultName = "Draft"
            }).Build();
        var pages = (await report.PaginateAsync()).Pages;
        Assert.Equal(new[] { "COPY", "FINAL" }, pages.Select(p => p.PageSetup.Watermark!.Text!.Value));
        Assert.All(pages, p => Assert.Equal(image, p.PageSetup.Watermark!.Image));
        Assert.Equal("DRAFT", Draft.Appearance.Text!.Value);
    }

    [Fact]
    public async Task PaginateAsync_NestedGroups_OverridesGroupWithExplicitRule()
    {
        var report = Invoice(2).Group("Outer", "Fields.Id", _ => { }).Group("Inner", "Fields.Id", _ => { })
            .Watermarks(new WatermarkPolicy
            {
                Marks = EquatableArray.Create<NamedWatermark>(Draft, Paid),
                Groups = EquatableDictionary<string, string>.Empty.SetItem("Outer", "Paid").SetItem("Inner", "Draft"),
                Rules = EquatableArray.Create<WatermarkRule>(new WatermarkRule(WatermarkPages.First, null, "Page.Number = 1"))
            }).Build();
        var pages = (await report.PaginateAsync()).Pages;
        Assert.Null(pages[0].PageSetup.Watermark);
        Assert.Equal(Draft.Appearance, pages[1].PageSetup.Watermark);
    }

    [Theory]
    [InlineData("Fields.Price")]
    [InlineData("Sum(1)")]
    [InlineData("Variables.HiddenField")]
    [InlineData("Parameters.Missing")]
    [InlineData("ReportItems.Total")]
    [InlineData("RowNumber()")]
    public void Build_UnavailableReference_RejectsDormantRule(string expression)
    {
        var builder = Invoice().Watermarks(new WatermarkPolicy
        {
            Rules = EquatableArray.Create<WatermarkRule>(new WatermarkRule(WatermarkPages.All, null), new WatermarkRule(WatermarkPages.Last, null, expression))
        });
        Assert.Throws<InvalidOperationException>(() => builder.Build());
    }

    [Fact]
    public void Build_InvalidCatalog_RejectsDuplicateAndMissingReferences()
    {
        Assert.Throws<InvalidOperationException>(() => Invoice().Watermarks(new WatermarkPolicy
        {
            Marks = EquatableArray.Create<NamedWatermark>(Draft, Draft with { Name = "draft" })
        }).Build());
        Assert.Throws<InvalidOperationException>(() => Invoice().Watermarks(new WatermarkPolicy
        {
            Rules = EquatableArray.Create<WatermarkRule>(new WatermarkRule(WatermarkPages.All, "Missing"))
        }).Build());
    }

    [Fact]
    public void Resolve_UnknownImageKey_RejectsExternalResource()
    {
        var report = Invoice().Watermarks(new WatermarkPolicy
        {
            Marks = EquatableArray.Create<NamedWatermark>(Draft with { ImageKeyExpression = "'https://example.com/image.png'" }),
            DefaultName = "Draft"
        }).Build();
        var resolver = new WatermarkResolver(report.Definition);
        Assert.False(resolver.RequiresTotalPages);
        Assert.Throws<InvalidOperationException>(() => resolver.Resolve(new ReportExpressionContext()));
    }
}
