using Reporting.Viewer.Blazor;
using Reporting.Output.Pdf;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
using System.Globalization;
namespace Reporting.Designer.Blazor.Components;

public partial class PreviewMode
{
    [CascadingParameter] private ReportDesigner? Designer { get; set; }
    /// <summary>Optional host authorization and preparation callback for preview detail reports.</summary>
    [Parameter] public Func<Reporting.Layout.ReportDrillthrough, CancellationToken, Task<Reporting.Layout.PreparedReport>>? OpenDetailAsync { get; set; }
    /// <summary>Optional restriction for hyperlinks in the preview.</summary>
    [Parameter] public Func<string, bool>? AllowHyperlink { get; set; }

    [Parameter] public Reporting.Layout.PreparedReport? Prepared { get; set; }
    [Parameter] public EventCallback OnRefresh { get; set; }
    [Parameter] public bool ShowParameters { get; set; }
    [Parameter] public EventCallback OnParameters { get; set; }
    [Parameter] public EventCallback<string> OnSource { get; set; }
    [Parameter] public IReadOnlyList<byte[]> Pages { get; set; } = [];
    [Parameter] public int CurrentPage { get; set; }
    [Parameter] public EventCallback OnExit { get; set; }
    [Parameter] public EventCallback<int> OnPageChanged { get; set; }
    /// <summary>Exporters available in the preview. PDF is the default action when registered.
    /// An empty collection hides the export control.</summary>
    [Parameter] public IReadOnlyList<ExporterDescriptor>? Exporters { get; set; }
    /// <summary>Fires when the user selects an export format. The owner
    /// resolves the exporter, paginates if needed, and triggers the download.</summary>
    [Parameter] public EventCallback<ExporterDescriptor> OnExport { get; set; }
    [Parameter] public EventCallback OnPrint { get; set; }
    /// <summary>True while an export is running: export and print stay disabled so a second click is visibly refused
    /// instead of being silently dropped.</summary>
    [Parameter] public bool IsBusy { get; set; }
    /// <summary>Physical paper width in mm — drives the preview-page rectangle. Defaults to
    /// A4 (210mm) so existing call sites that don't pass a PageSetup still get a sane result.</summary>
    [Parameter] public double PaperWidthMm { get; set; } = 210.0;
    /// <summary>Zoom percentage (25–400). Optional — falls back to internal state when no
    /// parent provides one, so existing callers keep working without changes.</summary>
    [Parameter] public int Zoom { get; set; } = 100;
    [Parameter] public EventCallback<int> ZoomChanged { get; set; }

    // Local backing fields used only when the parent doesn't control Zoom.
    private int _zoom => Zoom > 0 ? Zoom : 100;

    [Parameter] public double RasterScale { get; set; } = 1;
    public Task ZoomByAsync(int step) => _viewer?.AdjustZoomAsync(step) ?? Task.CompletedTask;
    private ReportViewer? _viewer;
    private bool _detailActive;
    private bool _browse;
    [Parameter] public bool Mobile { get; set; }
    private bool _more;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (Mobile) _options = _options with { InitialZoomMode = ReportViewerZoomMode.FitWidth };
    }

    private ReportViewerOptions _options = new()
    {
        ShowPrint = false,
        ShowExport = false,
        InitialZoomMode = ReportViewerZoomMode.FitPage
    };

    private void SwitchFormat() => _options = _options with
    {
        PageFormat = _options.PageFormat == ReportViewerPageFormat.Svg
            ? ReportViewerPageFormat.Png : ReportViewerPageFormat.Svg
    };

    private int PageCount => Prepared?.PageCount ?? Pages?.Count ?? 0;
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Parameter] public EventCallback OnCancelSigning { get; set; }
    private PdfProtectionPrompt? ProtectionPrompt => OperatingSystem.IsBrowser() ? null :
        (Services.GetService(typeof(IPdfDownloadPolicy)) as IPdfDownloadPolicy)?.Prompt;

    private Task ProtectAsync(ExporterDescriptor descriptor)
    {
        if (IsArchive(descriptor) && descriptor.Exporter is IProfiledPdfExporter { AllowProfileSelection: true } pdf)
            descriptor = descriptor with { Exporter = pdf.WithProfile(PdfProfile.Standard) };
        return OnExport.InvokeAsync(descriptor with { Protect = true });
    }

    private bool _signing;
    private ISignedPdfDownloads? Signing => OperatingSystem.IsBrowser() ? null :
        Services.GetService(typeof(ISignedPdfDownloads)) as ISignedPdfDownloads;

    private async Task SignAsync(ExporterDescriptor descriptor, PdfProfile profile)
    {
        if (ExportDisabled || _signing || Signing is not { } signing || !signing.Supports(profile)) return;
        _signing = true;
        try
        {
            await OnExport.InvokeAsync(descriptor with { Exporter = signing.Create(profile, PageCount) });
        }
        finally
        {
            _signing = false;
        }
    }

    private bool ExportDisabled => PageCount == 0 || IsBusy;

    private ExporterDescriptor? PrimaryExporter =>
        Exporters?.FirstOrDefault(e => string.Equals(e.Format, "pdf", StringComparison.OrdinalIgnoreCase))
        ?? Exporters?.FirstOrDefault(e => e.IsPrimary)
        ?? Exporters?.FirstOrDefault();

    private static bool IsArchive(ExporterDescriptor descriptor) =>
        descriptor.Exporter is IProfiledPdfExporter { Profile: PdfProfile.PdfA2b };

    private Task ExportAlternatePdf(ExporterDescriptor descriptor)
    {
        if (descriptor.Exporter is not IProfiledPdfExporter { AllowProfileSelection: true } exporter)
            return Task.CompletedTask;
        var profile = IsArchive(descriptor) ? PdfProfile.Standard : PdfProfile.PdfA2b;
        return OnExport.InvokeAsync(descriptor with { Exporter = exporter.WithProfile(profile) });
    }

    private string ExportTitle(ExporterDescriptor exporter) =>
        exporter.UsesDefaultDescription ? T(exporter.Description) : exporter.Description;

    /// <summary>Pixels per mm to keep the preview consistent with the design canvas
    /// (A4 = 210mm = 720px).</summary>
    private const double PxPerMm = 720.0 / 210.0;

    private string PreviewPageStyle
    {
        get
        {
            var widthPx = (PaperWidthMm * PxPerMm).ToString("F2", CultureInfo.InvariantCulture);
            var scale = (_zoom / 100.0).ToString("F2", CultureInfo.InvariantCulture);
            // padding:0 removes the design CSS's default 15mm internal padding — the rendered
            // PNG already includes the report's own margins, so any extra padding here would
            // double the visual margin and make Thermal previews look extra-padded.
            return $"width:{widthPx}px;padding:0;transform:scale({scale});transform-origin:top center;";
        }
    }

    private Task OnExitClicked() => OnExit.InvokeAsync();
    private Task OnPrintClicked() => OnPrint.InvokeAsync();

    private Task GoTo(int index)
    {
        if (PageCount == 0)
        {
            return Task.CompletedTask;
        }
        var clamped = Math.Clamp(index, 0, PageCount - 1);
        return OnPageChanged.InvokeAsync(clamped);
    }

    private Task SetZoom(int z) => ZoomChanged.InvokeAsync(Math.Clamp(z, 25, 400));
}
