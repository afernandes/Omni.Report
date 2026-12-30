using Reporting.Layout;
using Reporting.Rendering.Skia;

namespace Reporting.Output.Pdf.Signing;

public static class SignedPdfOperationExtensions
{
    public static Task ExportAsync(this SignedPdfExporter exporter, RenderedReport report,
        Stream output, Action<PdfOperationBuilder> configure, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return exporter.WithOptions(configure).ExportAsync(report, output, cancellationToken);
    }

    public static Task ExportAsync(this SignedPdfExporter exporter, IPreparedPageSource report,
        Stream output, Action<PdfOperationBuilder> configure, CancellationToken cancellationToken = default,
        PageRange? selection = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return exporter.WithOptions(configure).ExportAsync(report, output, selection, cancellationToken);
    }

    public static Task DrawAsync(this SignedPdfExporter exporter, string title, Stream output,
        Action<SkiaPdfRenderingContext> draw, Action<PdfOperationBuilder> configure,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return exporter.WithOptions(configure).DrawAsync(title, output, draw, cancellationToken);
    }
}
