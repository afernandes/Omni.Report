using System.Globalization;
using System.Text;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Printing;
using Reporting.Samples.CanvasViewer;
using Reporting.Samples.CanvasViewer.Components;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public sealed class CanvasViewerTests : BunitContext
{
    private readonly PackingSlipReport _factory = new();
    private readonly RecordingReportPrinter _printer = new();
    private byte[]? _download;
    private static byte[] Receipt => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "receipt-v4.repdoc"));

    public CanvasViewerTests()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Services.AddOmniReportViewer();
        Services.AddSingleton(_factory);
        Services.AddSingleton<IReportPrinter>(_printer);
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupVoid("omniViewer.download", call =>
        {
            if (call.Arguments[2] is not DotNetStreamReference reference) return false;
            using var buffer = new MemoryStream();
            reference.Stream.CopyTo(buffer);
            _download = buffer.ToArray();
            return true;
        }).SetVoidResult();
    }

    [Fact]
    public async Task Open_MultipleSavedPages_PrintsAndExportsTheOriginalDrawingWithoutGenerating()
    {
        var reference = new PackingSlipReport().Create();
        using var stream = new MemoryStream();
        RenderedReportFile.Save(reference, stream);
        var host = Render<PackingSlipViewer>();
        Assert.Empty(host.FindAll(".omni-viewer"));
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(stream.ToArray(), "slips.repdoc"));
        host.WaitForElement(".page-svg", TimeSpan.FromSeconds(5));
        var opened = Assert.IsType<RepDocPageSource>(host.FindComponent<ReportViewer>().Instance.PreparedReport);
        Assert.Equal(reference.PageCount, opened.PageCount);
        for (int index = 0; index < reference.PageCount; index++)
        {
            var expected = reference.Pages[index];
            var actual = opened.GetPage(index);
            Assert.Equal(expected.PageSetup.PageWidth, actual.PageSetup.PageWidth);
            Assert.Equal(expected.PageSetup.PageHeight, actual.PageSetup.PageHeight);
            Assert.Equal(expected.Primitives.ToArray(), actual.Primitives.ToArray());
        }
        host.Find("button[title='Next page']").Click();
        Assert.Contains("PS-1043", host.Find(".page-svg").TextContent);
        await host.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Equal(opened.Materialize(), _printer.Document);
        await host.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        var referenceStream = Assert.IsType<DotNetStreamReference>(download.Arguments[2]);
        Assert.False(referenceStream.Stream.CanRead);
        using var pdf = PdfDocument.Open(_download!);
        Assert.Equal(2, pdf.NumberOfPages);
        Assert.Contains("PS-1042", pdf.GetPage(1).Text);
        Assert.Contains("PS-1043", pdf.GetPage(2).Text);
        Assert.Equal(0, _factory.GenerationCount);
    }

    [Fact]
    public async Task Save_ReopenedBatches_PreservesAllPagesAndPrintsSelectedRange()
    {
        var pages = Enumerable.Range(1, 3).Select(number => new RenderedPage(number, PhysicalPageSetup.A4Portrait,
            new(Enumerable.Range(1, 32).Select(i => (LayoutPrimitive)new DrawRectanglePrimitive
            {
                Bounds = new Rectangle(new Unit(i * 30), new Unit(number * 100), new Unit(10), new Unit(90)),
                Fill = new Reporting.Rendering.BrushStyle(Reporting.Styling.Color.Blue)
            })))).ToArray();
        using var input = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Batch", new(pages)), input);
        var host = Render<PackingSlipViewer>();
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(input.ToArray(), "bars.repdoc"));
        host.WaitForElement(".page-svg", TimeSpan.FromSeconds(10));
        host.Find(".output-mode").Change("range");
        host.Find(".output-range").Input("2-3");
        await host.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Equal(pages[1..], _printer.Document!.Pages.ToArray());
        await host.Find(".save-document").ClickAsync(new MouseEventArgs());
        using var saved = new MemoryStream(_download!);
        using var package = RenderedReportFile.OpenPackage(saved, new() { MaxMaterializedBytes = 1 });
        using var selected = package.OpenPages([2, 0, 2]);
        Assert.Equal(new[] { pages[2], pages[0], pages[2] }, selected.ToArray());
        Assert.Equal(0, _factory.GenerationCount);
    }

    [Fact]
    public async Task Generate_SaveAndReopen_OnlyGeneratesOnExplicitRequest()
    {
        var host = Render<PackingSlipViewer>();
        host.Find(".generate").Click();
        await host.Find(".save-document").ClickAsync(new MouseEventArgs());
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        Assert.False(Assert.IsType<DotNetStreamReference>(download.Arguments[2]).Stream.CanRead);
        var bytes = Assert.IsType<byte[]>(_download);
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(bytes, "saved.repdoc"));
        host.WaitForAssertion(() => Assert.Equal("saved.repdoc", host.Find(".document-name").TextContent));
        Assert.Equal(1, _factory.GenerationCount);
    }

    [Fact]
    public async Task Open_IndexedPackage_SearchesAndOutputsOnlyTheRequestedPage()
    {
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new PackingSlipReport().Create(), stream);
        var host = Render<PackingSlipViewer>();
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(stream.ToArray(), "slips.repdoc"));
        host.WaitForElement(".page-svg", TimeSpan.FromSeconds(5));
        var viewer = host.FindComponent<ReportViewer>().Instance;
        Assert.Null(viewer.Report);
        var package = Assert.IsType<RepDocPageSource>(viewer.PreparedReport);
        host.Find(".search-trigger").Click();
        host.Find(".search-query input").Input("PS-1043");
        await host.Find(".run-search").ClickAsync(new MouseEventArgs());
        host.Find(".search-hit").Click();
        Assert.Equal("2", host.Find(".page-input").GetAttribute("value"));
        host.Find(".output-mode").Change("current");
        await host.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Equal(package.GetPage(1), Assert.Single(_printer.Document!.Pages));
        host.Find(".output-mode").Change("range");
        host.Find(".output-range").Input("2-3");
        Assert.True(host.Find("button[title='Export PDF']").HasAttribute("disabled"));
        host.Find(".output-range").Input("1");
        await host.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        var referenceStream = Assert.IsType<DotNetStreamReference>(download.Arguments[2]);
        Assert.False(referenceStream.Stream.CanRead);
        using var pdf = PdfDocument.Open(_download!);
        Assert.Equal(1, pdf.NumberOfPages);
        Assert.Contains("PS-1042", pdf.GetPage(1).Text);
        Assert.Equal(0, _factory.GenerationCount);
        host.Find(".generate").Click();
        Assert.Throws<ObjectDisposedException>(() => package.GetPage(0));
    }

    [Fact]
    public async Task Print_OverBudgetSelection_RefusesBeforeDispatchAndLeavesBorrowedPackageOpen()
    {
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new PackingSlipReport().Create(), stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream, new RepDocLimits { MaxMaterializedBytes = 1 });
        var viewer = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, package)
            .Add(v => v.Options, new ReportViewerOptions { ShowOutputPageSelector = true }));
        Assert.Equal("current", viewer.Find(".output-mode").GetAttribute("value"));
        viewer.Find(".output-mode").Change("all");
        await viewer.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Null(_printer.Document);
        Assert.Contains("smaller range", viewer.Find(".omni-viewer-error").TextContent);
        viewer.Instance.Dispose();
        Assert.Equal(2, package.PageCount);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("version")]
    [InlineData("oversized")]
    public async Task Open_RejectedReplacement_PreservesOriginalReceiptAndPrintDestination(string scenario)
    {
        var bytes = Receipt;
        Services.Configure<DocumentOpenOptions>(options => options.MaxBytes = bytes.Length);
        var host = Render<PackingSlipViewer>();
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(bytes, "receipt.repdoc"));
        host.WaitForElement(".page-svg", TimeSpan.FromSeconds(5));
        var receipt = Assert.IsType<RepDocPageSource>(host.FindComponent<ReportViewer>().Instance.PreparedReport);
        Assert.True(receipt.GetPage(0).PageSetup.IsContinuous);
        var rejected = scenario switch
        {
            "version" => Encoding.UTF8.GetBytes("""{"format":"Omni.Report.Document","version":2}"""),
            "oversized" => new byte[bytes.Length + 1],
            _ => "invalid"u8.ToArray()
        };
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(rejected, "other.repdoc"));
        var error = host.WaitForElement(".error", TimeSpan.FromSeconds(5));
        Assert.Contains(scenario == "oversized" ? "exceeds" : "unsupported version", error.TextContent);
        Assert.Same(receipt, host.FindComponent<ReportViewer>().Instance.PreparedReport);
        await host.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Equal(receipt.Materialize(), _printer.Document);
        Assert.Equal(0, _factory.GenerationCount);
    }
}
