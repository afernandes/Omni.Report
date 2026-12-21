using Reporting.Paper;
using SkiaSharp;

namespace Reporting.Rendering.Skia;

internal static class SkiaWatermarkRenderer
{
    public static void Draw(SKCanvas canvas, PhysicalPageSetup page, float height, float dpi, WatermarkLayer layer,
        Action<SKCanvas, string, float, float, SKFont, SKPaint>? drawTextRun = null,
        Func<SKTypeface, SKTypeface>? substituteTypeface = null, int? maxImageDpi = null)
    {
        if (page.Watermark is not { Enabled: true } mark) return;
        var area = WatermarkLayout.Area(page, height, dpi);
        if (area.Width <= 0 || area.Height <= 0) return;
        using var state = new SKAutoCanvasRestore(canvas);
        canvas.ClipRect(new SKRect(area.Left, area.Top, area.Right, area.Bottom));
        if (mark.Image is { Enabled: true, Opacity: > 0, Data.Count: > 0 } image && image.Layer == layer)
        {
            using var data = SKData.CreateCopy(image.Data.ToArray());
            using var source = SKImage.FromEncodedData(data);
            if (source is not null)
            {
                var bounds = WatermarkLayout.ImageBounds(image, area, source.Width, source.Height, dpi);
                var rect = new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                using var reduced = SkiaImageResolution.Reduce(source, rect, dpi, maxImageDpi);
                var raster = reduced ?? source;
                using var transform = new SKAutoCanvasRestore(canvas);
                canvas.RotateDegrees((float)(image.Angle % 360), rect.MidX, rect.MidY);
                using var paint = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(image.Opacity * 255)) };
                if (image.Mode == WatermarkImageMode.Tile)
                {
                    canvas.Translate(rect.Left, rect.Top);
                    canvas.Scale(rect.Width / raster.Width, rect.Height / raster.Height);
                    using var tiles = raster.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
                    paint.Shader = tiles;
                    canvas.DrawRect(canvas.LocalClipBounds, paint);
                }
                else
                {
                    canvas.DrawImage(raster, rect, SKSamplingOptions.Default, paint);
                }
            }
        }
        if (mark.Text is { Enabled: true, Opacity: > 0, Value.Length: > 0 } text && text.Layer == layer)
        {
            canvas.RotateDegrees(WatermarkLayout.Angle(text, area), area.X + area.Width / 2, area.Y + area.Height / 2);
            var bounds = WatermarkLayout.TextBounds(area, dpi);
            var style = WatermarkLayout.TextStyle(text);
            if (drawTextRun is null)
                SkiaPrimitiveRenderer.DrawText(canvas, text.Value, bounds, style, dpi, substituteTypeface);
            else
                SkiaPrimitiveRenderer.DrawTextRuns(canvas, text.Value, bounds, style, dpi, drawTextRun);
        }
    }
}
