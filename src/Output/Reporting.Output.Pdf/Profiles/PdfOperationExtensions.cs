using Reporting.Layout;
using Reporting.Rendering.Skia;

namespace Reporting.Output.Pdf;

public static class PdfOperationExtensions
{
    public static IConfigurablePdfExporter WithOptions(this IConfigurablePdfExporter exporter,
        Action<PdfOperationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentNullException.ThrowIfNull(configure);
        var operation = new PdfOperationBuilder();
        configure(operation);
        return exporter.WithOptions(operation);
    }

    public static Task ExportAsync(this IConfigurablePdfExporter exporter, RenderedReport report,
        Stream output, Action<PdfOperationBuilder> configure, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return exporter.WithOptions(configure).ExportAsync(report, output, cancellationToken);
    }

    public static Task ExportAsync(this IConfigurablePdfExporter exporter, IPreparedPageSource report,
        Stream output, Action<PdfOperationBuilder> configure, CancellationToken cancellationToken = default,
        PageRange? selection = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return exporter.WithOptions(configure).ExportAsync(report, output, selection, cancellationToken);
    }

    public static SkiaPdfRenderingContext CreateCanvasContext(this PdfExportOptions options, Stream output,
        string title, Action<PdfOperationBuilder> configure, bool leaveOpen = false) =>
        options.ForExport(configure).CreateCanvasContext(output, title, leaveOpen);
}
