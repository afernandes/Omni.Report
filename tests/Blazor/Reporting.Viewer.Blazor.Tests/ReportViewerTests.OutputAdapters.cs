using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output.Pdf;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public void Export_HostPdfOptions_UsesConfiguredProducer()
    {
        Services.AddSingleton(new PdfExportOptions { Producer = "CustomPdfHost" });
        ReportExportEventArgs? download = null;
        var cut = Render<ReportViewer>(parameters => parameters
            .Add(viewer => viewer.Report, BuildSampleReport())
            .Add(viewer => viewer.OnExported, args => { download = args; }));
        cut.Find("button[title='Export PDF']").Click();
        cut.WaitForState(() => download is not null, TimeSpan.FromSeconds(10));
        Assert.Contains("CustomPdfHost", System.Text.Encoding.ASCII.GetString(download!.Bytes.ToArray()));
    }

    [Fact]
    public void Export_SigningDisabled_DoesNotOfferSignedProfiles()
    {
        Services.AddSingleton(new PdfExportOptions { AllowProfileSelection = true });
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, BuildSampleReport()));
        Assert.Empty(cut.FindAll(".pdf-profile option[value^='Signed']"));
    }

    [Fact]
    public void Export_ChangeDocument_DiscardsPendingSignatureChoice()
    {
        var downloads = new TestSignedDownloads();
        Services.AddSingleton<ISignedPdfDownloads>(downloads);
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        Assert.Empty(cut.FindAll("option[value='SignedPdfA2b']"));
        cut.Find(".pdf-profile select").Change("SignedStandard");
        Assert.Equal("Signed PDF", cut.Find(".pdf-action button").TextContent.Trim());
        cut.Render(p => p.Add(v => v.Report, report with { Name = "Replacement" }));
        Assert.Equal("PDF", cut.Find(".pdf-action button").TextContent.Trim());
        Assert.Equal(0, downloads.Requests);
    }

    [Fact]
    public void Export_SelectableArchive_UsesRequestedProfile()
    {
        Services.AddSingleton(new PdfExportOptions { AllowProfileSelection = true });
        ReportExportEventArgs? download = null;
        var cut = Render<ReportViewer>(parameters => parameters
            .Add(viewer => viewer.Report, BuildSampleReport())
            .Add(viewer => viewer.OnExported, args => { download = args; }));
        cut.Find(".pdf-profile select").Change("PdfA2b");
        cut.Find("button[title='Export PDF/A-2b']").Click();
        cut.WaitForState(() => download is not null, TimeSpan.FromSeconds(10));
        Assert.Contains("pdfaid:part", System.Text.Encoding.ASCII.GetString(download!.Bytes.ToArray()));
    }

    [Theory]
    [InlineData(ReportViewerPageFormat.Svg)]
    [InlineData(ReportViewerPageFormat.Png)]
    public void Render_HostOutputAdapters_UsesSelectedPreviewAndPdfFactory(ReportViewerPageFormat format)
    {
        var output = new TrackingBrowserOutput();
        Services.AddSingleton(new PdfExportOptions { Producer = "CustomPdfHost" });
        Services.AddSingleton<IPagePreviewRenderer>(output);
        Services.AddSingleton<IPdfExporterFactory>(output);
        ReportExportEventArgs? download = null;
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(parameters => parameters
            .Add(viewer => viewer.Report, report)
            .Add(viewer => viewer.Options, new ReportViewerOptions { PageFormat = format })
            .Add(viewer => viewer.OnExported, args => { download = args; }));
        Assert.Equal(format == ReportViewerPageFormat.Svg, output.SvgCount > 0);
        Assert.Equal(format == ReportViewerPageFormat.Png, output.PngCount > 0);
        cut.Find("button[title='Export PDF']").Click();
        cut.WaitForState(() => download is not null, TimeSpan.FromSeconds(10));
        Assert.Equal(1, output.PdfCount);
        Assert.NotEmpty(download!.Bytes);
    }

    [Fact]
    public void Export_AsyncCallbacks_CanCancelOrConfigureOneDownload()
    {
        var calls = new List<string>();
        var downloads = new List<ReportExportEventArgs>();
        var cut = Render<ReportViewer>(parameters => parameters
            .Add(viewer => viewer.Report, BuildSampleReport())
            .Add(viewer => viewer.OnExporting, args =>
            {
                calls.Add(args.Format);
                args.Cancel = calls.Count == 1;
                args.FileName = "order/42";
            })
            .Add(viewer => viewer.OnPdfExporting, async args =>
            {
                await Task.Yield();
                calls.Add(args.FileName);
                args.Options.Title("Order42");
            })
            .Add(viewer => viewer.OnExported, args => downloads.Add(args)));
        cut.Find("button[title='Export PDF']").Click();
        Assert.Equal(["pdf"], calls);
        Assert.Empty(downloads);
        cut.Find("button[title='Export PDF']").Click();
        cut.WaitForState(() => downloads.Count == 1, TimeSpan.FromSeconds(10));
        Assert.Equal(["pdf", "pdf", "order/42"], calls);
        Assert.Equal("order_42.pdf", downloads[0].FileName);
        Assert.Contains("Order42", System.Text.Encoding.ASCII.GetString(downloads[0].Bytes));
    }
}
