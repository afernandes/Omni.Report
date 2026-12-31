using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Globalization;
using Reporting.Output;
using Reporting.Output.Svg;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task ChangeLanguage_AppliedParameter_PreservesValueAndPrintsTranslatedPages()
    {
        var report = Sample42_LocalizedDashboard.Build();
        var source = new ReportViewerSource(report.TemplateDefinition, (language, values, token) =>
            (language is null ? report : report.WithLanguage(language)).PrepareAsync(values, cancellationToken: token));
        var printer = new RecordingReportPrinter();
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source).Add(v => v.Printer, printer));
        await viewer.Find(".report-language").ChangeAsync(new ChangeEventArgs { Value = "pt" });
        Assert.Empty(viewer.FindAll(".page-svg"));
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        Assert.Contains("Escolha uma região", viewer.Find("dialog").TextContent);
        Assert.Equal("Sul", viewer.Find(".parameter-field option[value=S]").TextContent);
        await viewer.Find(".parameter-field select").ChangeAsync(new ChangeEventArgs { Value = "S" });
        await viewer.Find("form").SubmitAsync();
        viewer.WaitForAssertion(() => Assert.Contains("Região S", viewer.Find(".page-svg").TextContent));
        await viewer.Find(".report-language").ChangeAsync(new ChangeEventArgs { Value = "" });
        viewer.WaitForAssertion(() => Assert.Contains("Region S", viewer.Find(".page-svg").TextContent));
        await viewer.Find(".report-language").ChangeAsync(new ChangeEventArgs { Value = "pt" });
        await viewer.Find("button[title=Print]").ClickAsync(new MouseEventArgs());
        Assert.Contains(printer.Document!.Pages[0].Primitives.OfType<DrawTextPrimitive>(), item => item.Text == "Resumo Região S");
        Assert.Empty(viewer.FindAll(".additional-export"));
    }

    [Fact]
    public async Task ChangeLanguage_FailedPreparation_KeepsOriginalAndFixedValues()
    {
        var report = Sample42_LocalizedDashboard.Build();
        var calls = new List<object?>();
        var source = new ReportViewerSource(report.TemplateDefinition, (language, values, token) =>
        {
            calls.Add(values["Region"]);
            if (language is not null) throw new InvalidOperationException("Private failure");
            return report.PrepareAsync(values, cancellationToken: token);
        })
        {
            FixedValues = new Dictionary<string, FixedReportParameter> { ["Region"] = new("S") }
        };
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source));
        viewer.WaitForAssertion(() => Assert.Contains("Region S", viewer.Find(".page-svg").TextContent));
        await viewer.Find(".report-language").ChangeAsync(new ChangeEventArgs { Value = "de" });
        Assert.Single(calls);
        await viewer.Find(".report-language").ChangeAsync(new ChangeEventArgs { Value = "pt" });
        Assert.Equal(new object?[] { "S", "S" }, calls);
        Assert.Contains("Region S", viewer.Find(".page-svg").TextContent);
        Assert.Contains("Could not change", viewer.Find("[role=alert]").TextContent);
        Assert.DoesNotContain("Private failure", viewer.Markup);
    }

    [Fact]
    public async Task ChangeLanguage_CanvasSource_RedrawsOnlyForLiveSource()
    {
        var catalog = Sample42_LocalizedDashboard.Build().TemplateDefinition.GetTranslationCatalog();
        int drawings = 0;
        var source = new ReportViewerSource(catalog, (messages, _) =>
        {
            drawings++;
            using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
            recorder.DrawPage(PageSetup.A4Portrait, page =>
                page.Text(messages, "sales.Title", "Monthly sales", text => text.At(15, 15).Size(160, 12)));
            return Task.FromResult(recorder.ToRenderedReport());
        }, initialLanguage: new ReportLanguage("pt-BR"));
        Services.AddSingleton<IReportExporter>(new SvgExporter());
        byte[] bytes = [];
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source)
            .Add(v => v.Options, new ReportViewerOptions { ShowAdditionalExports = true })
            .Add(v => v.OnExported, args => { bytes = args.Bytes; args.HandledByHost = true; }));
        viewer.WaitForAssertion(() => Assert.Contains("Vendas mensais", viewer.Find(".page-svg").TextContent));
        await viewer.Find(".report-language").ChangeAsync(new ChangeEventArgs { Value = "" });
        viewer.WaitForAssertion(() => Assert.Contains("Monthly sales", viewer.Find(".page-svg").TextContent));
        await viewer.Find(".additional-export").ChangeAsync(new ChangeEventArgs { Value = "svg" });
        Assert.Contains("Monthly sales", System.Text.Encoding.UTF8.GetString(bytes));
        Assert.Equal(2, drawings);
        using var snapshot = await source.PrepareAsync(source.InitialValues, CancellationToken.None);
        var frozen = Render<ReportViewer>(p => p.Add(v => v.PreparedReport, snapshot));
        Assert.Empty(frozen.FindAll(".report-language"));
        frozen.WaitForAssertion(() => Assert.Contains("Vendas mensais", frozen.Find(".page-svg").TextContent));
        Assert.Equal(3, drawings);
    }
}
