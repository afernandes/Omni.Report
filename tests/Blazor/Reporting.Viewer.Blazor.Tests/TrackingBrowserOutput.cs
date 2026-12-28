using Reporting.Layout;
using Reporting.Output;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class TrackingBrowserOutput : IPagePreviewRenderer, IPdfExporterFactory
{
    public int SvgCount { get; private set; }
    public int PngCount { get; private set; }
    public int PdfCount { get; private set; }

    public (string SvgMarkup, double AspectRatio) RenderSvg(RenderedPage page)
    {
        SvgCount++;
        return BrowserReportOutput.Default.RenderSvg(page);
    }

    public (byte[] Png, double AspectRatio) RenderPng(RenderedPage page, float dpi)
    {
        PngCount++;
        return BrowserReportOutput.Default.RenderPng(page, dpi);
    }

    public IReportExporter CreatePdf(string? title)
    {
        PdfCount++;
        return new PagePdfDecorator((IPageReportExporter)BrowserReportOutput.Default.CreatePdf(title));
    }
}
