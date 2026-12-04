using AngleSharp.Html.Dom;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Paper;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    private static RenderedReport CreateReport(int pageCount) =>
        new("Reader controls", new(Enumerable.Range(1, pageCount)
            .Select(number => new RenderedPage(number, PageSetup.A4Portrait, new([]))).ToArray()));

    [Theory]
    [InlineData("999", 100)]
    [InlineData("0", 1)]
    [InlineData("", 100)]
    [InlineData("1.5", 100)]
    public void ChangePage_InvalidOrOutOfRangeInput_ShowsEffectivePage(string input, int expected)
    {
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(100)));
        cut.Find("button[aria-label='Last page']").Click();
        cut.Find(".page-input").Change(input);

        cut.Find(".page-input").GetAttribute("value").Should().Be(expected.ToString());
        cut.Find("[role=status]").TextContent.Should().Be($"Page {expected} of 100");
        cut.Find(".page-image").GetAttribute("alt").Should().Be($"Page {expected} of 100");
    }

    [Fact]
    public void Zoom_CustomLevelsAndKeyboardSteps_KeepsEffectiveValueInSelector()
    {
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, CreateReport(1))
            .Add(v => v.Options, new ReportViewerOptions { InitialZoomPercent = 150, ZoomPresets = [25, 150, 400] }));
        cut.Find("button[aria-label='Zoom in']").Click();
        ((IHtmlSelectElement)cut.Find(".zoom-select")).Value.Should().Be("175");
        cut.Find(".page-wrap").GetAttribute("style").Should().Contain("scale(1.75)");
        cut.Find(".omni-viewer-stage").KeyDown(new KeyboardEventArgs { Key = "-" });
        ((IHtmlSelectElement)cut.Find(".zoom-select")).Value.Should().Be("150");
        cut.Find(".zoom-select").Change("400");
        cut.Find("button[aria-label='Zoom in']").HasAttribute("disabled").Should().BeTrue();
    }

    [Theory]
    [InlineData(false, "No report loaded.")]
    [InlineData(true, "This report has no pages.")]
    public void Render_WithoutPages_AnnouncesZeroAndDisablesDocumentActions(bool provideDocument, string message)
    {
        Services.AddSingleton<Reporting.Output.IReportExporter>(new UpperCaseXlsxExporter());
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, provideDocument ? CreateReport(0) : null));
        cut.Find(".omni-viewer-empty").TextContent.Should().Be(message);
        cut.Find("[role=status]").TextContent.Should().Be("0 pages");
        cut.Find(".page-input").GetAttribute("value").Should().Be("0");
        cut.FindAll(".omni-viewer-toolbar :is(button, input, select):not([disabled])").Should().BeEmpty();
        cut.Find(".omni-viewer-stage").KeyDown(new KeyboardEventArgs { Key = "+" });
        ((IHtmlSelectElement)cut.Find(".zoom-select")).Value.Should().Be("100");
    }

    [Fact]
    public async Task Export_FailedDownload_ShowsRetryAndClearsAlertWhenDownloadStarts()
    {
        JSInterop.SetupVoid("omniViewer.download", _ => true).SetException(new JSException("Download unavailable."));
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1)));
        await cut.Find("button[aria-label='Export PDF']").ClickAsync(new MouseEventArgs());
        cut.Find("[role=alert]").TextContent.Should().Be("The PDF download could not start. Select PDF again to retry.");
        JSInterop.SetupVoid("omniViewer.download", _ => true).SetVoidResult();
        await cut.Find("button[aria-label='Export PDF']").ClickAsync(new MouseEventArgs());
        cut.FindAll("[role=alert]").Should().BeEmpty();
        JSInterop.Invocations["omniViewer.download"].Should().HaveCount(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Export_FailedDownload_AlwaysDeliversBytesAndHonorsHostHandling(bool handleDownload)
    {
        JSInterop.SetupVoid("omniViewer.download", _ => true).SetException(new JSException("Download unavailable."));
        ReportExportEventArgs? generated = null;
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1))
            .Add(v => v.OnExported, args =>
            {
                generated = args;
                args.HandledByHost = handleDownload;
            }));
        await cut.Find("button[aria-label='Export PDF']").ClickAsync(new MouseEventArgs());
        generated!.BrowserDownloadStarted.Should().BeFalse();
        generated.Bytes.Should().NotBeEmpty();
        cut.FindAll("[role=alert]").Should().HaveCount(handleDownload ? 0 : 1);
    }

    [Fact]
    public async Task Export_HostCallbackFailsAfterDownload_ReportsThatDownloadAlreadyStarted()
    {
        JSInterop.SetupVoid("omniViewer.download", _ => true).SetVoidResult();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1))
            .Add(v => v.OnExported, _ => Task.FromException(new InvalidOperationException("Host failure."))));
        await cut.Find("button[aria-label='Export PDF']").ClickAsync(new MouseEventArgs());
        cut.Find("[role=alert]").TextContent.Should().Be(
            "The PDF download started, but the application could not finish processing the export.");
        JSInterop.Invocations["omniViewer.download"].Should().ContainSingle();
    }

    [Fact]
    public void Configure_IndependentHostsAndInstanceOptions_UsesIsolatedValuesInTheViewer()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["InitialZoomPercent"] = "135" }).Build();
        Services.Configure<ReportViewerOptions>(configuration);
        Services.AddOmniReportViewer(o => o.ZoomPresets[0] = 44);
        var second = new ServiceCollection().AddOmniReportViewer(o => o.ZoomPresets[0] = 47);
        using var otherHost = second.BuildServiceProvider();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1)));

        ((IHtmlSelectElement)cut.Find(".zoom-select")).Value.Should().Be("135");
        cut.Find(".zoom-select option[value='44']").Should().NotBeNull();
        Services.GetRequiredService<ReportViewerOptions>().Should().BeSameAs(
            Services.GetRequiredService<IOptions<ReportViewerOptions>>().Value);
        otherHost.GetRequiredService<ReportViewerOptions>().ZoomPresets[0].Should().Be(47);
        Services.GetRequiredService<ReportViewerOptions>().ZoomPresets[0].Should().Be(44);
        ReportViewerOptions.Default.ZoomPresets[0].Should().Be(25);
        var instance = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1))
            .Add(v => v.Options, new ReportViewerOptions { InitialZoomPercent = 85 }));
        ((IHtmlSelectElement)instance.Find(".zoom-select")).Value.Should().Be("85");
    }
}
