using Reporting.Rendering.Skia;
using SkiaSharp;

namespace Reporting.Output.Pdf;

public static class PdfProfileRendering
{
    /// <summary>Creates a direct vector canvas. Use the prepared document exporter for mandatory verification.</summary>
    public static SkiaPdfRenderingContext CreateCanvasContext(this PdfExportOptions options, Stream output,
        string title, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (options.Profile == PdfProfile.PdfA2b && options.ArchiveValidator is not null)
            throw new InvalidOperationException("Use the prepared PDF exporter when archive verification is required.");
        return new SkiaPdfRenderingContext(output, CreateMetadata(options, title), leaveOpen, new(), options.MaxImageDpi)
        {
            IncludePageForm = options.IncludePageForm,
            PaperMode = options.EffectivePaper,
            FormDestination = options.FormDestination
        };
    }

    internal static SKDocumentPdfMetadata CreateMetadata(PdfExportOptions options, string reportName)
    {
        var timestamp = options.CreationDate ?? DateTimeOffset.UtcNow.UtcDateTime;
        return new SKDocumentPdfMetadata
        {
            PdfA = options.Profile == PdfProfile.PdfA2b,
            Title = options.Title ?? reportName,
            Author = options.Author ?? string.Empty,
            Subject = options.Subject ?? string.Empty,
            Keywords = options.Keywords ?? string.Empty,
            Producer = options.Producer,
            Creator = options.Creator ?? options.Producer,
            Creation = timestamp,
            Modified = timestamp,
            EncodingQuality = options.CompressImages ? options.ImageQuality : SKDocumentPdfMetadata.DefaultEncodingQuality,
        };
    }
}
