using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Xml;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// The export flow reflects what the host registered and never fails silently: the File menu lists the registered
/// exporters (not a fixed list), the preview refuses clicks visibly while an export runs, and a failure reaches the
/// author instead of only the server's stderr.
/// </summary>
public sealed class ExportFlowTests : BunitContext
{
    [Fact]
    public void TopBar_FileMenu_ListsRegisteredExporters()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ExporterDescriptor[] exporters =
        [
            new(new SkiaPdfExporter(), "PDF", "Portable Document Format", "file-text"),
            new(new XmlExporter(), "XML", "Export as XML", "file-code"),
        ];
        var topBar = Render<TopBar>(p => p.Add(x => x.Commands, DesignerCommandCatalog.Build(exporters))
            .AddCascadingValue(new DesignerMenuCoordinator()));

        topBar.FindAll("button").First(b => b.TextContent.Trim() == "File").Click();

        var exportItems = topBar.FindAll(".dropdown-item").Select(i => i.TextContent.Trim())
            .Where(t => t.StartsWith("Export", StringComparison.Ordinal)).ToList();
        exportItems.Should().BeEquivalentTo(["Export PDF", "Export XML", "Export RDL (.rdl)"],
            "DOCX, CSV and the other formats were not registered, so they must not appear");
    }

    [Fact]
    public void PreviewMode_AlternateFormatSelected_ExportsOnceAndKeepsPdfAsDefault()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ExporterDescriptor[] exporters =
        [
            new(new XmlExporter(), "XML", "Export as XML", "file-code", IsPrimary: true),
            new(new SkiaPdfExporter(), "Document", "Custom PDF label", "file-text"),
            new(new FailingExporter(), "Custom", "Custom format", "file"),
        ];
        var exported = new List<ExporterDescriptor>();
        var preview = Render<PreviewMode>(p => p.Add(x => x.Pages, [new byte[] { 1 }])
            .Add(x => x.Exporters, exporters).Add(x => x.OnExport, exported.Add));

        preview.Find("button[title='Custom PDF label']").Click();
        preview.FindAll(".dropdown-item").Should().BeEmpty();
        preview.Find("button[aria-label='More export formats']").Click();
        exported.Should().Equal(exporters[1]);
        preview.FindAll(".dropdown-item").Select(b => b.TextContent.Trim()).Should().Equal("XML", "Custom");
        preview.Find(".dropdown-item[title='Export as XML']").Click();
        preview.FindAll(".dropdown-item").Should().BeEmpty();
        preview.Find("button[title='Custom PDF label']").Click();
        exported.Should().Equal(exporters[1], exporters[0], exporters[1]);
    }

    [Theory]
    [InlineData(true, "Custom")]
    [InlineData(false, "XML")]
    public void PreviewMode_PdfUnavailable_ExportsPreferredOrFirstFormat(bool preferCustom, string expected)
    {
        ExporterDescriptor[] exporters =
        [
            new(new XmlExporter(), "XML", "Export as XML", "file-code"),
            new(new FailingExporter(), "Custom", "Export custom format", "file", IsPrimary: preferCustom),
        ];
        var exported = new List<ExporterDescriptor>();
        var preview = Render<PreviewMode>(p => p.Add(x => x.Pages, [new byte[] { 1 }])
            .Add(x => x.Exporters, exporters).Add(x => x.OnExport, exported.Add));

        preview.Find(".split-main").Click();

        exported.Should().ContainSingle().Which.Label.Should().Be(expected);
    }

    [Fact]
    public void PreviewMode_NoExporters_ShowsPrintWithoutExportControl()
    {
        var preview = Render<PreviewMode>(p => p.Add(x => x.Pages, [new byte[] { 1 }]));

        preview.FindAll(".export-split").Should().BeEmpty();
        preview.FindAll("button").Single(b => b.TextContent.Trim() == "Print")
            .HasAttribute("disabled").Should().BeFalse();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void PreviewMode_ExportUnavailable_DisablesBothHalves(bool busy, bool hasPages)
    {
        ExporterDescriptor[] exporters =
        [
            new(new SkiaPdfExporter(), "PDF", "Export PDF", "file-text"),
            new(new XmlExporter(), "XML", "Export XML", "file-code"),
        ];
        var preview = Render<PreviewMode>(p => p.Add(x => x.IsBusy, busy)
            .Add(x => x.Pages, hasPages ? [new byte[] { 1 }] : Array.Empty<byte[]>())
            .Add(x => x.Exporters, exporters));

        preview.Find("button[title='Export PDF']").HasAttribute("disabled").Should().BeTrue();
        preview.Find("button[aria-label='More export formats']").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void PreviewMode_ExportInProgress_DisablesExportAndPrint()
    {
        ExporterDescriptor[] exporters = [new(new XmlExporter(), "XML", "Export as XML", "file-code")];
        var preview = Render<PreviewMode>(p => p
            .Add(x => x.Pages, [new byte[] { 1 }])
            .Add(x => x.Exporters, exporters)
            .Add(x => x.IsBusy, true));

        preview.FindAll("button[title='Export as XML']").Should().ContainSingle()
            .Which.HasAttribute("disabled").Should().BeTrue();
        preview.FindAll("button[aria-label='More export formats']").Should().BeEmpty();
        preview.FindAll("button").Single(b => b.TextContent.Contains("Print")).HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public async Task ReportDesigner_ExporterFailure_ShowsReason()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IExporterRegistry>(new ExporterRegistry(
            [new ExporterDescriptor(new FailingExporter(), "Quebrado", "Sempre falha", "file")], []));
        var state = new DesignerState();
        state.Parameters.Clear(); // the sample parameters would open the prompt and wait for the author
        var designer = Render<ReportDesigner>(p => p.Add(x => x.InitialState, state));

        designer.FindAll("button").First(b => b.TextContent.Trim() == "File").Click();
        await designer.InvokeAsync(() => designer.FindAll(".dropdown-item")
            .Single(i => i.TextContent.Contains("Export Quebrado")).Click());

        designer.WaitForAssertion(() =>
            designer.Find(".designer-alert").TextContent.Should().Contain("Quebrado").And.Contain("disco cheio"),
            TimeSpan.FromSeconds(10));
    }

    private sealed class FailingExporter : IReportExporter
    {
        public string Format => "quebrado";
        public string FileExtension => ".bin";
        public string ContentType => "application/octet-stream";
        public void Export(RenderedReport report, Stream output) => throw new IOException("disco cheio");
    }
}
