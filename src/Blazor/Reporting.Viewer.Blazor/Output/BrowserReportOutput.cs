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

    /// <inheritdoc />
    public IReportExporter CreatePdf(string? title) => new SkiaPdfExporter(new PdfExportOptions { Title = title });

    /// <inheritdoc />
    public (string SvgMarkup, double AspectRatio) RenderSvg(RenderedPage page)
    {
        var fragment = new SvgExporter().RenderPage(page);
        return (fragment.SvgMarkup, fragment.WidthPt / fragment.HeightPt);
    }

    /// <inheritdoc />
    public (byte[] Png, double AspectRatio) RenderPng(RenderedPage page, float dpi)
    {
        using var renderer = new SkiaRenderingContext(dpi);
        RenderedReportPlayer.PlayPage(page, renderer);
        var surface = renderer.Pages[0];
        return (surface.PngBytes, (double)surface.WidthPx / surface.HeightPx);
    }
}
