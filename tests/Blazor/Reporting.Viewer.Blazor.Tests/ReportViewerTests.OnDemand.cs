using System.Buffers.Binary;
using System.Diagnostics;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Theory]
    [InlineData(false, ReportViewerPageFormat.Svg)]
    [InlineData(true, ReportViewerPageFormat.Svg)]
    [InlineData(false, ReportViewerPageFormat.Png)]
    [InlineData(true, ReportViewerPageFormat.Png)]
    public async Task Navigate_HundredPageRegister_RendersOnlyRequestedPagesAndEvictsTheOldest(
        bool usePrepared, ReportViewerPageFormat format)
    {
        var sample = Sample22_DispatchRegister.Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources,
        });
        var rendered = usePrepared ? null : await sample.PaginateAsync();
        prepared.PageCount.Should().Be(100);
        prepared.Sections.Select(s => s.PageIndex).Should().Equal(Enumerable.Range(0, 10).Select(i => i * 10));

        int renders = 0;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "OmniReport",
            Sample = (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllData,
            ActivityStarted = activity =>
            {
                if (activity.OperationName == "report.render") Interlocked.Increment(ref renders);
            },
        };
        ActivitySource.AddActivityListener(listener);
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, rendered)
            .Add(v => v.PreparedReport, usePrepared ? prepared : null)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = format, UseCompactSectionPicker = true }));
        string Source() => format == ReportViewerPageFormat.Svg
            ? cut.Find(".page-svg svg").TextContent : cut.Find(".page-image").GetAttribute("src")!;
        void Jump(int number) => cut.Find(".page-input").Change(number.ToString());

        renders.Should().Be(1);
        var first = Source();
        cut.FindAll(".section-select option").Should().HaveCount(10);
        Jump(90);
        renders.Should().Be(2);
        var ninetieth = Source();
        ninetieth.Should().NotBe(first);
        Jump(1);
        Source().Should().Be(first);
        Jump(90);
        renders.Should().Be(2);
        cut.Find(".section-select").Change("9");
        cut.Find(".page-input").GetAttribute("value").Should().Be("91");
        renders.Should().Be(3);
        Jump(92);
        renders.Should().Be(4);
        Jump(90);
        renders.Should().Be(4);
        Jump(1);
        renders.Should().Be(5, "the initial page was evicted when page 92 was requested");

        if (format == ReportViewerPageFormat.Svg)
        {
            var svg = cut.Find(".page-svg").InnerHtml;
            cut.Find(".zoom-select").Change("200");
            renders.Should().Be(5);
            cut.Find(".page-svg").InnerHtml.Should().Be(svg);
            return;
        }

        string? displayWidth = cut.Find(".page-image").GetAttribute("width");
        cut.Find(".zoom-select").Change("200");
        renders.Should().Be(6);
        cut.Find(".page-image").GetAttribute("width").Should().Be(displayWidth);
        PngWidth(Source()).Should().BeInRange(2 * PngWidth(first) - 1, 2 * PngWidth(first) + 1);
        cut.Render(p => p.Add(v => v.Options, new ReportViewerOptions { PageFormat = ReportViewerPageFormat.Png, RenderDpi = 72 }));
        renders.Should().Be(7);
        PngWidth(Source()).Should().BeLessThan(2 * PngWidth(first));
    }

    private static int PngWidth(string uri)
    {
        var png = Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]);
        return BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
    }

    [Fact]
    public async Task ChangeReport_BorrowedPreparedDocument_ResetsNavigationAndLeavesStorageWithTheOwner()
    {
        var sample = Sample22_DispatchRegister.Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources,
        });
        var original = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, original).Add(v => v.PreparedReport, prepared)
            .Add(v => v.Options, new ReportViewerOptions { UseCompactSectionPicker = true }));
        cut.Find(".section-select").Change("8");
        cut.Find(".page-input").GetAttribute("value").Should().Be("81");

        cut.Render(p => p.Add(v => v.PreparedReport, null));
        cut.Find(".page-input").GetAttribute("value").Should().Be("1");
        cut.Find(".page-of").TextContent.Should().Be($"/ {original.PageCount}");
        cut.FindAll(".section-select").Should().BeEmpty();
        prepared.GetPage(80).PageNumber.Should().Be(81);
        cut.Render(p => p.Add(v => v.Report, null));
        cut.FindAll(".page-wrap").Should().BeEmpty();
        cut.Render(p => p.Add(v => v.PreparedReport, prepared));
        cut.Instance.Dispose();
        prepared.GetPage(99).PageNumber.Should().Be(100);
    }

    [Fact]
    public async Task Export_PreparedDocument_PassesAllPagesToTheExporterAndKeepsTheOriginalName()
    {
        var exporter = new GatedXlsxExporter();
        Services.AddSingleton<Reporting.Output.IReportExporter>(exporter);
        var sample = Sample22_DispatchRegister.Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources,
        });
        ReportExportEventArgs? exported = null;
        var cut = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, prepared)
            .Add(v => v.OnExported, args => { exported = args; }));
        var export = cut.Find("button[title='Export XLSX']").ClickAsync(new MouseEventArgs());
        await exporter.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            cut.Render(p => p.Add(v => v.PreparedReport, null));
            prepared.Dispose();
        }
        finally
        {
            exporter.Release.TrySetResult();
        }
        await export;
        exporter.Report!.PageCount.Should().Be(100);
        exporter.Report.Pages[99].Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text).Should().Contain("DS-0100");
        exported!.FileName.Should().Be("Dispatch register.xlsx");
    }

    [Fact]
    public void SelectSection_TwoTargetsOnOnePage_FocusesTheChosenPositionWithoutChangingTheImage()
    {
        var first = new DrawRectanglePrimitive { BookmarkId = "bm-First" };
        var second = first with
        {
            BookmarkId = "bm-Second",
            Bounds = new(Reporting.Geometry.Unit.FromInch(1), Reporting.Geometry.Unit.FromInch(5), default, default),
        };
        var report = new RenderedReport("Routes", new([new RenderedPage(1, PageSetup.A4Portrait, new([first, second]))]));
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = ReportViewerPageFormat.Png, UseCompactSectionPicker = true }));
        string? image = cut.Find(".page-image").GetAttribute("src");
        cut.Find(".section-select").Change("1");
        var target = cut.Find(".section-target");
        target.GetAttribute("aria-label").Should().Be("Second");
        var width = int.Parse(cut.Find(".page-image").GetAttribute("width")!, System.Globalization.CultureInfo.InvariantCulture);
        var height = Math.Ceiling(PageSetup.A4Portrait.PageHeight.ToPixels(96));
        var coordinates = target.GetAttribute("style")!.Split(';')
            .Select(part => double.Parse(part.Split(':')[1].TrimEnd('%'), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        coordinates[0].Should().BeApproximately(96d * 100 / width, 0.001);
        coordinates[1].Should().BeApproximately(480d * 100 / height, 0.001);
        cut.Find(".page-image").GetAttribute("src").Should().Be(image);
        JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Should().ContainSingle();
        cut.Find("button[title='Go to the start of the selected section']").Click();
        JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Should().HaveCount(2);
    }

    [Fact]
    public async Task Print_PreparedDocument_SendsAllPagesToTheSelectedDriver()
    {
        var sample = Sample22_DispatchRegister.Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources,
        });
        var printer = new RecordingReportPrinter();
        var cut = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, prepared).Add(v => v.Printer, printer));
        await cut.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        printer.Document!.PageCount.Should().Be(100);
        printer.Document.Name.Should().Be(prepared.Name);
        printer.Document.Pages[89].Should().Be(prepared.GetPage(89));
        printer.Document.Diagnostics.Should().Equal(prepared.Diagnostics);
    }

    [Fact]
    public void GetSections_RepeatedAnchorsAndLabels_PreservesDistinctTargetsInPhysicalOrder()
    {
        var anchor = new DrawRectanglePrimitive { BookmarkId = "bm-Intro" };
        var named = anchor with { BookmarkId = "dm-group", DocMapLabel = "First route" };
        var another = named with { BookmarkId = "bm-alternate" };
        var report = new RenderedReport("Routes", new([
            new RenderedPage(8, PageSetup.A4Portrait, new([anchor, anchor, named, another])),
            new RenderedPage(15, PageSetup.A4Portrait, new([anchor, named, named with { DocMapLabel = "Next route" }])),
        ]));
        report.GetSections().Should().Equal(
            new ReportSection("Intro", "bm-Intro", 0), new ReportSection("First route", "dm-group", 0),
            new ReportSection("First route", "bm-alternate", 0), new ReportSection("Next route", "dm-group", 1));
    }
}
