using System.Globalization;
using System.Text;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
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
    private static byte[] Receipt => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "receipt-v1.repdoc"));

    public CanvasViewerTests()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Services.AddOmniReportViewer();
        Services.AddSingleton(_factory);
        Services.AddSingleton<IReportPrinter>(_printer);
        JSInterop.Mode = JSRuntimeMode.Loose;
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
        var opened = host.FindComponent<ReportViewer>().Instance.Report;
        Assert.NotNull(opened);
        Assert.Equal(reference.PageCount, opened.PageCount);
        for (int index = 0; index < reference.PageCount; index++)
        {
            var expected = reference.Pages[index];
            var actual = opened.Pages[index];
            Assert.Equal(expected.PageSetup.PageWidth, actual.PageSetup.PageWidth);
            Assert.Equal(expected.PageSetup.PageHeight, actual.PageSetup.PageHeight);
            Assert.Equal(expected.Primitives.ToArray(), actual.Primitives.ToArray());
        }
        host.Find("button[title='Next page']").Click();
        Assert.Contains("PS-1043", host.Find(".page-svg").TextContent);
        await host.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Same(opened, _printer.Document);
        await host.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        using var pdf = PdfDocument.Open(Assert.IsType<byte[]>(download.Arguments[2]));
        Assert.Equal(2, pdf.NumberOfPages);
        Assert.Contains("PS-1042", pdf.GetPage(1).Text);
        Assert.Contains("PS-1043", pdf.GetPage(2).Text);
        Assert.Equal(0, _factory.GenerationCount);
    }

    [Fact]
    public void Generate_SaveAndReopen_OnlyGeneratesOnExplicitRequest()
    {
        var host = Render<PackingSlipViewer>();
        host.Find(".generate").Click();
        host.Find(".save-document").Click();
        var download = Assert.Single(JSInterop.Invocations["omniViewer.download"]);
        var bytes = Assert.IsType<byte[]>(download.Arguments[2]);
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(bytes, "saved.repdoc"));
        host.WaitForAssertion(() => Assert.Equal("saved.repdoc", host.Find(".document-name").TextContent));
        Assert.Equal(1, _factory.GenerationCount);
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
        var receipt = host.FindComponent<ReportViewer>().Instance.Report;
        Assert.True(Assert.Single(receipt!.Pages).PageSetup.IsContinuous);
        var rejected = scenario switch
        {
            "version" => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\"version\": 1", "\"version\": 2")),
            "oversized" => new byte[bytes.Length + 1],
            _ => "invalid"u8.ToArray()
        };
        host.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(rejected, "other.repdoc"));
        var error = host.WaitForElement(".error", TimeSpan.FromSeconds(5));
        Assert.Contains(scenario == "oversized" ? "exceeds" : "unsupported version", error.TextContent);
        Assert.Same(receipt, host.FindComponent<ReportViewer>().Instance.Report);
        await host.Find("button[title='Print']").ClickAsync(new MouseEventArgs());
        Assert.Same(receipt, _printer.Document);
        Assert.Equal(0, _factory.GenerationCount);
    }
}
