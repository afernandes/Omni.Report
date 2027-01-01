using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Rendering.Skia;

namespace Reporting.Viewer.Blazor;

/// <summary>Default browser output adapters, used when a host has not registered a replacement.</summary>
public sealed class BrowserReportOutput : IPagePreviewRenderer, IPdfExporterFactory
{
    /// <summary>Shared stateless defaults. Each render operation owns its drawing context.</summary>
    public static BrowserReportOutput Default { get; } = new();

    private readonly PdfExportOptions _options;

    public BrowserReportOutput() : this(PdfExportOptions.Default) { }

    public BrowserReportOutput(PdfExportOptions options) =>
        _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <summary>Prefers a host factory, then shared PDF settings, then the built-in defaults.</summary>
    public static IPdfExporterFactory ResolvePdfFactory(IServiceProvider services) =>
        services.GetService<IPdfExporterFactory>() ??
        (services.GetService<PdfExportOptions>() is { } options ? new BrowserReportOutput(options) : Default);

    public PdfProfile Profile => _options.Profile;
    public bool AllowProfileSelection => _options.AllowProfileSelection;
    public bool AllowBrowserPrinting => _options.AllowBrowserPrinting;

    public IReportExporter CreatePrintPdf(string? title) =>
        new SkiaPdfExporter(_options.ForPurpose(PdfPurpose.Print) with { Title = _options.Title ?? title });

    /// <inheritdoc />
    public IReportExporter CreatePdf(string? title) =>
        new SkiaPdfExporter(_options.ForPurpose(PdfPurpose.Download) with { Title = _options.Title ?? title });

    /// <inheritdoc />
    public (string SvgMarkup, double AspectRatio) RenderSvg(RenderedPage page)
    {
        var fragment = new SvgExporter { FormDestination = Reporting.Paper.PageFormDestination.Preview }.RenderPage(page);
        return (fragment.SvgMarkup, fragment.WidthPt / fragment.HeightPt);
    }

    /// <inheritdoc />
    public (byte[] Png, double AspectRatio) RenderPng(RenderedPage page, float dpi)
    {
        using var renderer = new SkiaRenderingContext(dpi) { FormDestination = Reporting.Paper.PageFormDestination.Preview };
        RenderedReportPlayer.PlayPage(page, renderer);
        var surface = renderer.Pages[0];
        return (surface.PngBytes, (double)surface.WidthPx / surface.HeightPx);
    }
}
