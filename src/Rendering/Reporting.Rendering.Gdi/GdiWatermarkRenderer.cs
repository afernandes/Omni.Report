using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using Reporting.Paper;

namespace Reporting.Rendering.Gdi;

[SupportedOSPlatform("windows")]
internal static class GdiWatermarkRenderer
{
    public static void Draw(Graphics graphics, PageSetup page, float height, float dpi, WatermarkLayer layer)
    {
        if (page.Watermark is not { Enabled: true } mark) return;
        var area = WatermarkLayout.Area(page, height, dpi);
        if (area.Width <= 0 || area.Height <= 0) return;
        var state = graphics.Save();
        try
        {
            graphics.SetClip(area, CombineMode.Intersect);
            if (mark.Image is { Enabled: true, Data.Count: > 0, Opacity: > 0 } image && image.Layer == layer)
                DrawImage(graphics, image, area, dpi);
            if (mark.Text is { Enabled: true, Value.Length: > 0, Opacity: > 0 } text && text.Layer == layer)
            {
                graphics.TranslateTransform(area.X + area.Width / 2, area.Y + area.Height / 2);
                graphics.RotateTransform(WatermarkLayout.Angle(text, area));
                var style = WatermarkLayout.TextStyle(text);
                using var brush = new SolidBrush(style.ForeColor.ToGdiColor());
                using var font = new Font(text.Font.Family, (float)text.Font.Size * dpi / 72,
                    text.Font.Style.ToGdiFontStyle(), GraphicsUnit.Pixel);
                using var format = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                graphics.DrawString(text.Value, font, brush, PointF.Empty, format);
            }
        }
        finally { graphics.Restore(state); }
    }

    private static void DrawImage(Graphics graphics, WatermarkImage image, RectangleF area, float dpi)
    {
        using var stream = new MemoryStream(image.Data.ToArray(), writable: false);
        using var source = Image.FromStream(stream);
        var bounds = WatermarkLayout.ImageBounds(image, area, source.Width, source.Height, dpi);
        using var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix { Matrix33 = (float)image.Opacity });
        var state = graphics.Save();
        try
        {
            graphics.TranslateTransform(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            graphics.RotateTransform((float)(image.Angle % 360));
            graphics.TranslateTransform(-bounds.Width / 2, -bounds.Height / 2);
            if (image.Mode == WatermarkImageMode.Tile)
            {
                // Bake alpha once. GDI+ does not apply an image color matrix when filling with a texture brush.
                using var tile = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                using (var target = Graphics.FromImage(tile))
                {
                    target.DrawImage(source, new Rectangle(0, 0, tile.Width, tile.Height),
                        0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                }
                using var brush = new TextureBrush(tile, WrapMode.Tile);
                brush.ScaleTransform(bounds.Width / source.Width, bounds.Height / source.Height);
                using var clip = graphics.Clip;
                graphics.FillRegion(brush, clip);
            }
            else
            {
                PointF[] corners = [PointF.Empty, new(bounds.Width, 0), new(0, bounds.Height)];
                graphics.DrawImage(source, corners, new RectangleF(0, 0, source.Width, source.Height),
                    GraphicsUnit.Pixel, attributes);
            }
        }
        finally { graphics.Restore(state); }
    }
}
