using Reporting.Layout;
using Reporting.Viewer.Blazor;

namespace Reporting.Samples.CanvasViewer.Components;

public partial class PackingSlipViewer
{
    private static readonly ReportViewerOptions Options = new() { InitialZoomMode = ReportViewerZoomMode.FitPage };
    private readonly RenderedReport _report = PackingSlipReport.Create();
}
