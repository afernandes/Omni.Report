using Reporting.Paper;
using SkiaSharp;

namespace Reporting.Rendering.Skia;

internal static class SkiaPageFormRenderer
{
    internal static void Draw(SKCanvas canvas, PhysicalPageSetup page, float dpi,
        PageFormDestination destination = PageFormDestination.Export,
        PaperMode paper = PaperMode.UseDocumentSettings, int? maxImageDpi = null)
    {
        if (page.Form is not { } form || !form.Includes(destination, paper)) return;
        form.Validate(page);
        var box = form.GetBounds(page);
        var area = new System.Drawing.RectangleF(box.X.Px(dpi), box.Y.Px(dpi), box.Width.Px(dpi), box.Height.Px(dpi));
        using var data = SKData.CreateCopy(form.Data.ToArray());
        using var image = SKImage.FromEncodedData(data) ?? throw new InvalidDataException("Cannot decode page form.");
        var placement = new WatermarkImage(form.Data)
        {
            Mode = form.PreserveAspectRatio ? WatermarkImageMode.Zoom : WatermarkImageMode.Stretch
        };
        var bounds = WatermarkLayout.ImageBounds(placement, area, image.Width, image.Height, dpi);
        using var state = new SKAutoCanvasRestore(canvas);
        canvas.ClipRect(new SKRect(area.Left, area.Top, area.Right, area.Bottom));
        var target = new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        using var reduced = SkiaImageResolution.Reduce(image, target, dpi, maxImageDpi);
        canvas.DrawImage(reduced ?? image, target, SKSamplingOptions.Default, null);
    }
}
