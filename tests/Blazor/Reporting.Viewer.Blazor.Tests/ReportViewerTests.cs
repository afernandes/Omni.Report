using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Viewer.Blazor;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests : Bunit.BunitContext
{
    public ReportViewerTests()
    {
        // These interaction tests locate controls by their English accessible names.
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        // The viewer pulls ReportViewerOptions from DI.
        Services.AddOmniReportViewer();
        // bUnit's JSInterop module — calls to omniViewer.download are catched and treated as
        // a no-op so the export tests don't need a real browser.
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule("./_content/Reporting.Viewer.Blazor/ViewerParameterPanel.razor.js");
        JSInterop.SetupModule("./_content/Reporting.Viewer.Blazor/ReportViewer.razor.js")
            .SetupVoid("enableSvgInteraction", _ => true).SetVoidResult();
    }

    private static RenderedReport BuildSampleReport()
        => Sample01_VendasPorCliente.Build().PaginateAsync().GetAwaiter().GetResult();

    [Fact]
    public void Empty_state_when_report_is_null()
    {
        var cut = Render<ReportViewer>();
        cut.Find("[data-testid=omni-viewer]").Should().NotBeNull();
        cut.Markup.Should().Contain("No report loaded");
    }

    [Fact]
    public void Renders_toolbar_buttons_when_report_present()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report));

        // Toolbar contains navigation, zoom, export.
        cut.FindAll("button[title='First page']").Should().NotBeEmpty();
        cut.FindAll("button[title='Next page']").Should().NotBeEmpty();
        cut.FindAll("button[title='Export PDF']").Should().NotBeEmpty();
        cut.FindAll("button[title='Export XLSX']").Should().BeEmpty(
            "XLSX comes from the host: without a registered exporter there is no button that could not work");
    }

    [Fact]
    public void Renders_xlsx_button_whatever_the_casing_of_the_registered_format()
    {
        // The Designer's registry matches formats ignoring case; the Viewer must find the same registrations.
        Services.AddSingleton<Reporting.Output.IReportExporter>(new UpperCaseXlsxExporter());
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, BuildSampleReport()));

        cut.FindAll("button[title='Export XLSX']").Should().ContainSingle();
    }

    private sealed class UpperCaseXlsxExporter : Reporting.Output.IReportExporter
    {
        public string Format => "XLSX";
        public string FileExtension => ".xlsx";
        public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        public void Export(RenderedReport report, Stream output) => output.WriteByte(0);
    }

    [Fact]
    public void Renders_xlsx_button_when_the_host_registers_the_exporter()
    {
        Services.AddSingleton<Reporting.Output.IReportExporter>(new Reporting.Output.Excel.ExcelExporter());
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, BuildSampleReport()));

        cut.FindAll("button[title='Export XLSX']").Should().ContainSingle();
    }

    [Fact]
    public void Render_ExplicitPng_UsesAnImageDataUri()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { PageFormat = ReportViewerPageFormat.Png }));
        var img = cut.Find(".page-image");
        img.GetAttribute("src").Should().StartWith("data:image/png;base64,");
    }

    [Fact]
    public void Page_indicator_shows_total_count()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        cut.Markup.Should().Contain($"/ {report.Pages.Count}");
    }

    [Fact]
    public void Toolbar_can_be_hidden_via_options()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { ShowToolbar = false }));
        cut.FindAll(".omni-viewer-toolbar").Should().BeEmpty();
    }

    [Fact]
    public void Next_and_previous_buttons_are_initially_disabled_for_single_page_report()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        if (report.Pages.Count == 1)
        {
            cut.Find("button[title='Previous page']")
                .HasAttribute("disabled").Should().BeTrue();
            cut.Find("button[title='Next page']")
                .HasAttribute("disabled").Should().BeTrue();
        }
    }

    [Fact]
    public void Initial_zoom_reflects_options_value()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { InitialZoomPercent = 75 }));
        AssertManualZoom(cut, 75);
    }

    [Fact]
    public void ZoomIn_ManualMode_IncreasesPageWidth()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report));
        cut.Find("button[title='Zoom in']").Click();
        AssertManualZoom(cut, 125);
    }

    [Fact]
    public void Zoom_out_clamps_at_lower_bound()
    {
        var report = BuildSampleReport();
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.Options, new ReportViewerOptions { InitialZoomPercent = 25 }));
        cut.Find("button[title='Zoom out']").Click();
        cut.Find("button[title='Zoom out']").Click();
        // Stays at 25%.
        AssertManualZoom(cut, 25);
    }

    [Fact]
    public void Export_pdf_emits_on_exported_event()
    {
        var report = BuildSampleReport();
        ReportExportEventArgs? captured = null;
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.OnExported, args => { captured = args; }));

        cut.Find("button[title='Export PDF']").Click();
        // Wait one tick for the async export to complete.
        cut.WaitForState(() => captured is not null, TimeSpan.FromSeconds(10));

        captured.Should().NotBeNull();
        captured!.Extension.Should().Be("pdf");
        captured.FileName.Should().EndWith(".pdf");
        captured.Bytes.Should().NotBeEmpty();
        System.Text.Encoding.ASCII.GetString(captured.Bytes, 0, 5).Should().Be("%PDF-");
    }

    [Fact]
    public void Export_xlsx_emits_event_with_xlsx_bytes()
    {
        Services.AddSingleton<Reporting.Output.IReportExporter>(new Reporting.Output.Excel.ExcelExporter());
        var report = BuildSampleReport();
        ReportExportEventArgs? captured = null;
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.OnExported, args => { captured = args; }));

        cut.Find("button[title='Export XLSX']").Click();
        cut.Find(".excel-submit").Click();
        cut.WaitForState(() => captured is not null, TimeSpan.FromSeconds(10));

        captured.Should().NotBeNull();
        captured!.Extension.Should().Be("xlsx");
        captured.Bytes.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_xlsx_keeps_the_exported_report_name_when_the_viewer_report_changes(bool clearReport)
    {
        var exporter = new GatedXlsxExporter();
        Services.AddSingleton<Reporting.Output.IReportExporter>(exporter);
        var report = BuildSampleReport() with { Name = "Relatorio A" };
        ReportExportEventArgs? captured = null;
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.OnExported, args => { captured = args; }));

        var export = cut.Find("button[title='Export XLSX']").ClickAsync(new MouseEventArgs());
        await exporter.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            cut.Render(p => p.Add(v => v.Report, clearReport ? null : report with { Name = "Relatorio B" }));
        }
        finally
        {
            exporter.Release.TrySetResult();
        }
        await export.WaitAsync(TimeSpan.FromSeconds(10));

        exporter.Report.Should().BeSameAs(report);
        captured.Should().NotBeNull();
        captured!.FileName.Should().Be("Relatorio A.xlsx");
        captured.Bytes.Should().Equal([1]);
        JSInterop.Invocations["omniViewer.download"].Should().ContainSingle()
            .Which.Arguments[0].Should().Be("Relatorio A.xlsx");
    }

    private sealed class GatedXlsxExporter : Reporting.Output.IReportExporter
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public RenderedReport? Report { get; private set; }
        public string Format => "xlsx";
        public string FileExtension => ".xlsx";
        public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        public void Export(RenderedReport report, Stream output) => throw new NotSupportedException("Use ExportAsync.");

        public async Task ExportAsync(RenderedReport report, Stream output, CancellationToken cancellationToken = default)
        {
            Report = report;
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            output.WriteByte(1);
        }
    }

    [Fact]
    public void Print_WithoutDriver_InvokesHostCallback()
    {
        var report = BuildSampleReport();
        bool fired = false;
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, report)
            .Add(v => v.OnPrintRequestedWithoutDriver, () => fired = true));

        cut.Find("button[title='Print']").Click();
        cut.WaitForState(() => fired, TimeSpan.FromSeconds(5));

        fired.Should().BeTrue();
        JSInterop.Invocations["import"].Should().BeEmpty();
    }

    [Fact]
    public async Task Changing_report_resets_page_to_first()
    {
        var report1 = BuildSampleReport();
        // Await em vez de GetAwaiter().GetResult(): o analisador do xUnit sinaliza a chamada bloqueante
        // (xUnit1031), que num runner com contexto de sincronização pode travar em vez de falhar.
        var report2 = await Sample02_EspelhoProdutos.Build().PaginateAsync();

        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, report1));
        cut.Markup.Should().Contain("/ " + report1.Pages.Count);

        cut.Render(p => p.Add(v => v.Report, report2));
        cut.Markup.Should().Contain("/ " + report2.Pages.Count);
    }

    private static void AssertManualZoom(IRenderedComponent<ReportViewer> cut, int percent)
    {
        var pageNumber = int.Parse(cut.Find(".page-input").GetAttribute("value")!, System.Globalization.CultureInfo.InvariantCulture);
        var width = Math.Ceiling(cut.Instance.Report!.Pages[pageNumber - 1].PageSetup.PageWidth.ToPixels(96));
        var page = cut.Find(".page-wrap");
        page.GetAttribute("data-sizing").Should().Be("Manual");
        page.GetAttribute("style").Should().Contain(FormattableString.Invariant($"--manual-width:{width * percent / 100.0}px"));
    }
}
