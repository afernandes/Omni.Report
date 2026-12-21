using SkiaSharp;

namespace Reporting.Rendering.Skia;

internal static class SkiaImageResolution
{
    /// <summary>Returns an owned replacement only when resolution exceeds the requested limit.</summary>
    public static SKImage? Reduce(SKImage source, SKRect destination, float dpi, int? maximum,
        double visibleWidth = 1, double visibleHeight = 1)
    {
        if (maximum is null || visibleWidth <= 0 || visibleHeight <= 0 ||
            destination.Width <= 0 || destination.Height <= 0)
        {
            return null;
        }

        // A cropped fill uses only a fraction of the source. Preserve that fraction and compute
        // the placement from the original pixels so Native sizing is independent of resampling.
        var scale = maximum.Value / (double)dpi;
        int width = (int)Math.Min(source.Width, Math.Ceiling(destination.Width * scale / visibleWidth));
        int height = (int)Math.Min(source.Height, Math.Ceiling(destination.Height * scale / visibleHeight));
        if (width == source.Width && height == source.Height) return null;

        var info = new SKImageInfo(width, height, SKColorType.Bgra8888,
            source.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using var pixels = bitmap.PeekPixels();
        if (!source.ScalePixels(pixels, new SKSamplingOptions(SKFilterMode.Linear)))
        {
            throw new InvalidOperationException("Could not resize the image for output.");
        }
        bitmap.SetImmutable();
        return SKImage.FromBitmap(bitmap);
    }
}
