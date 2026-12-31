using Microsoft.AspNetCore.Components;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Viewer.Blazor;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class LocalizedDashboardPage
{
    private static readonly ReportViewerOptions ViewerOptions = new() { ShowAdditionalExports = true };
    private ReportViewerSource _source = default!;
    private bool? _canvasMode;

    [SupplyParameterFromQuery(Name = "canvas")] public bool Canvas { get; set; }

    protected override void OnParametersSet()
    {
        if (_canvasMode == Canvas) return;
        _canvasMode = Canvas;
        var report = Sample42_LocalizedDashboard.Build();
        var languages = new[] { new ReportLanguage("pt-BR") };
        _source = Canvas
            ? new ReportViewerSource(report.TemplateDefinition.GetTranslationCatalog(), DrawAsync, languages)
            : new ReportViewerSource(report.TemplateDefinition, (language, values, token) =>
                (language is null ? report : report.WithLanguage(language))
                    .PrepareAsync(values, cancellationToken: token), languages);
    }

    private static Task<RenderedReport> DrawAsync(ReportMessages messages, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page =>
            page.Text(messages, "sales.Title", "Monthly sales", text => text.At(15, 15).Size(160, 12)));
        return Task.FromResult(recorder.ToRenderedReport());
    }
}
