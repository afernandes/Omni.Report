using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

/// <summary>Creates trusted inline SVG or PNG data for the Viewer and Designer.</summary>
public interface IPagePreviewRenderer
{
    /// <summary>Returns trusted markup and the displayed width divided by height.</summary>
    (string SvgMarkup, double AspectRatio) RenderSvg(RenderedPage page);

    /// <summary>Returns PNG data and its aspect ratio at the bounded resolution requested by the Viewer.</summary>
    (byte[] Png, double AspectRatio) RenderPng(RenderedPage page, float dpi);
}
