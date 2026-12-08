using AngleSharp.Html.Dom;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Paper;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Theory]
    [InlineData(ReportViewerZoomMode.FitPage)]
    [InlineData(ReportViewerZoomMode.FitWidth)]
    public void Navigate_FittedReportWithMixedPageSizes_PreservesModeAndUsesCurrentAspectRatio(ReportViewerZoomMode mode)
    {
        var portrait = PageSetup.A4Portrait;
        var landscape = portrait with { Orientation = Orientation.Landscape };
        var report = new RenderedReport("Mixed paper", new([
            new RenderedPage(1, portrait, new([])),
            new RenderedPage(2, landscape, new([]))
        ]));
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { InitialZoomMode = mode }));

        cut.Find("button[aria-label='Next page']").Click();
        var page = cut.Find(".page-wrap");
        page.GetAttribute("data-sizing").Should().Be(mode.ToString());
        double ratio = Math.Ceiling(landscape.PageWidth.ToPixels(96)) / Math.Ceiling(landscape.PageHeight.ToPixels(96));
        page.GetAttribute("style").Should().Contain(FormattableString.Invariant($"--page-ratio:{ratio}"));
        ((IHtmlSelectElement)cut.Find(".zoom-select")).Value.Should().Be(mode.ToString());
        cut.Find(".zoom-select").Change("100");
        AssertManualZoom(cut, 100);
    }

    [Theory]
    [InlineData("FitWidth", "+", 77)]
    [InlineData("FitPage", "-", 27)]
    public async Task StepZoom_FittedPage_UsesDisplayedPercentageAsManualStartingPoint(string mode, string key, int expected)
    {
        var module = JSInterop.SetupModule("./_content/Reporting.Viewer.Blazor/ReportViewer.razor.js");
        module.Setup<double>("getZoomPercent", _ => true).SetResult(52.3);
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1)));
        cut.Find(".zoom-select").Change(mode);
        await cut.Find(".omni-viewer-stage").KeyDownAsync(new KeyboardEventArgs { Key = key });
        AssertManualZoom(cut, expected);
        ((IHtmlSelectElement)cut.Find(".zoom-select")).Value.Should().Be(expected.ToString());
    }

    [Fact]
    public async Task StepZoom_MeasurementUnavailable_AllowsManualZoomAndClearsAlert()
    {
        var module = JSInterop.SetupModule("./_content/Reporting.Viewer.Blazor/ReportViewer.razor.js");
        module.Setup<double>("getZoomPercent", _ => true).SetException(new JSException("Module unavailable."));
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, CreateReport(1)));
        cut.Find(".zoom-select").Change("FitPage");
        await cut.Find("button[aria-label='Zoom in']").ClickAsync(new MouseEventArgs());
        cut.Find("[role=alert]").TextContent.Should().Contain("Select a zoom percentage");
        cut.Find(".zoom-select").Change("125");
        AssertManualZoom(cut, 125);
        cut.FindAll("[role=alert]").Should().BeEmpty();
    }
}
