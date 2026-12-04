using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Printing;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    private const string PrintModule = "./_content/Reporting.Viewer.Blazor/reporting-print.js";
    private const string PrintButton = "button[title='Print']";

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Print_WithoutDriverOrCallback_OpensPdfOfRequestedPages(bool usePrepared, bool useRange)
    {
        var sample = Sample22_DispatchRegister.Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = sample.Definition,
            DataSources = sample.DataSources,
        });
        var report = usePrepared ? BuildSampleReport() : await sample.PaginateAsync();
        var module = JSInterop.SetupModule(PrintModule);
        using var received = new MemoryStream();
        module.SetupVoid("printPdf", call =>
        {
            var reference = (DotNetStreamReference)call.Arguments[0]!;
            reference.Stream.CopyTo(received);
            return true;
        }).SetVoidResult();
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.PreparedReport, usePrepared ? prepared : null)
            .Add(v => v.PrintOptions, useRange
                ? new PrintOptions("unused") { PageRange = (90, 91), DocumentName = "Route selection" }
                : null));

        await cut.Find(PrintButton).ClickAsync(new MouseEventArgs());
        module.Invocations["printPdf"].Should().ContainSingle()
            .Which.Arguments[1].Should().Be(useRange ? "Route selection" : "Dispatch register");
        using var pdf = PdfDocument.Open(received.ToArray());
        pdf.NumberOfPages.Should().Be(useRange ? 2 : 100);
        pdf.GetPage(1).Text.Should().Contain(useRange ? "DS-0090" : "DS-0001");
        pdf.GetPage(pdf.NumberOfPages).Text.Should().Contain(useRange ? "DS-0091" : "DS-0100");
        cut.FindAll("[role=alert]").Should().BeEmpty();
        cut.Find(PrintButton).HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public async Task Print_BrowserFailure_ShowsRecoveryAndAllowsRetry()
    {
        var module = JSInterop.SetupModule(PrintModule);
        var printing = module.SetupVoid("printPdf", _ => true);
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, BuildSampleReport()));
        printing.SetException(new JSException("The browser could not open the PDF."));
        await cut.Find(PrintButton).ClickAsync(new MouseEventArgs());
        cut.Find("[role=alert]").TextContent.Should().Contain("export the PDF");

        module.SetupVoid("printPdf", _ => true).SetVoidResult();
        await cut.Find(PrintButton).ClickAsync(new MouseEventArgs());
        cut.FindAll("[role=alert]").Should().BeEmpty();
    }

    [Fact]
    public async Task Print_RegisteredDriver_TakesPrecedenceOverHostCallbackAndBrowser()
    {
        var printer = new RecordingReportPrinter();
        Services.AddSingleton<IReportPrinter>(printer);
        bool callbackInvoked = false;
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.OnPrintRequestedWithoutDriver, () => callbackInvoked = true));
        await cut.Find(PrintButton).ClickAsync(new MouseEventArgs());

        printer.Document.Should().BeSameAs(report);
        callbackInvoked.Should().BeFalse();
        JSInterop.Invocations["import"].Should().BeEmpty();
    }

    [Fact]
    public void Print_WithoutPages_DisablesButton()
    {
        var cut = Render<ReportViewer>();
        cut.Find(PrintButton).HasAttribute("disabled").Should().BeTrue();
    }
}
