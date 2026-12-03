using Reporting.Layout;
using Reporting.Viewer.Blazor;

namespace Reporting.Designer.Blazor.Services;

/// <summary>Designer preview cache backed by the shared viewer rasterizer.</summary>
public sealed class PreviewPageCache : ReportPageImageCache
{
    /// <summary>Creates a preview over an in-memory report.</summary>
    public PreviewPageCache(RenderedReport report) : base(report) { }

    /// <summary>Creates a preview over a prepared report owned by the caller.</summary>
    public PreviewPageCache(PreparedReport report) : base(report) { }
}
