using Reporting.Layout;

namespace Reporting.Samples.CanvasViewer;

public sealed class DocumentOpenOptions
{
    public int MaxBytes { get; set; } = RenderedReportFile.DefaultMaxBytes;
}
