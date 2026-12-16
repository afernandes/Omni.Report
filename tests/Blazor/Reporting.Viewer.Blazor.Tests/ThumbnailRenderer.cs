using Reporting.Layout;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class ThumbnailRenderer : IPagePreviewRenderer
{
    public List<int> Previews { get; } = [];
    public List<int> Thumbnails { get; } = [];
    public int PayloadSize { get; set; }
    public int? Failure { get; set; }

    public (string SvgMarkup, double AspectRatio) RenderSvg(RenderedPage page)
    {
        Previews.Add(page.PageNumber);
        return BrowserReportOutput.Default.RenderSvg(page);
    }

    public (byte[] Png, double AspectRatio) RenderPng(RenderedPage page, float dpi)
    {
        Thumbnails.Add(page.PageNumber);
        if (page.PageNumber == Failure) throw new InvalidOperationException("Unavailable page.");
        if (PayloadSize > 0) return (new byte[PayloadSize], 1);
        return BrowserReportOutput.Default.RenderPng(page, dpi);
    }
}
