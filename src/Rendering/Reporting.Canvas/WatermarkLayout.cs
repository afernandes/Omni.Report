using System.Drawing;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Geometry shared by paginated graphics backends, in the target's coordinate units.</summary>
internal static class WatermarkLayout
{
    public static RectangleF Area(PhysicalPageSetup page, float height, float dpi)
    {
        float width = (float)page.PageWidth.ToPixels(dpi);
        if (page.Watermark?.Area != WatermarkArea.Content) return new(0, 0, width, height);
        var margins = page.Margins;
        return RectangleF.FromLTRB((float)margins.Left.ToPixels(dpi), (float)margins.Top.ToPixels(dpi),
            width - (float)margins.Right.ToPixels(dpi), height - (float)margins.Bottom.ToPixels(dpi));
    }

    public static float Angle(WatermarkText text, RectangleF area) => text.Rotation switch
    {
        WatermarkRotation.Horizontal => 0,
        WatermarkRotation.Vertical => -90,
        WatermarkRotation.ForwardDiagonal => -(float)(Math.Atan2(area.Height, area.Width) * 180 / Math.PI),
        WatermarkRotation.BackwardDiagonal => (float)(Math.Atan2(area.Height, area.Width) * 180 / Math.PI),
        _ => (float)(text.Angle % 360)
    };

    public static RectangleF ImageBounds(WatermarkImage image, RectangleF area, int pixelsWide, int pixelsHigh, float dpi)
    {
        double width = pixelsWide * dpi / 96d;
        double height = pixelsHigh * dpi / 96d;
        if (image.Mode == WatermarkImageMode.Stretch)
        {
            width = area.Width;
            height = area.Height;
        }
        else if (image.Mode == WatermarkImageMode.Zoom)
        {
            double fit = Math.Min(area.Width / width, area.Height / height);
            width *= fit;
            height *= fit;
        }
        float w = (float)(width * image.Scale);
        float h = (float)(height * image.Scale);
        bool origin = image.Mode is WatermarkImageMode.Normal or WatermarkImageMode.Tile;
        float x = (image.HorizontalAlignment ?? (origin ? HorizontalAlignment.Left : HorizontalAlignment.Center)) switch
        {
            HorizontalAlignment.Right => area.Width - w,
            HorizontalAlignment.Center => (area.Width - w) / 2,
            _ => 0
        };
        float y = (image.VerticalAlignment ?? (origin ? VerticalAlignment.Top : VerticalAlignment.Middle)) switch
        {
            VerticalAlignment.Bottom => area.Height - h,
            VerticalAlignment.Middle => (area.Height - h) / 2,
            _ => 0
        };
        return new(area.X + x, area.Y + y, w, h);
    }

    public static TextStyle TextStyle(WatermarkText text)
        => new(text.Font, text.Color with { A = (byte)Math.Round(text.Color.A * text.Opacity) },
            HorizontalAlignment.Center, VerticalAlignment.Middle, WordWrap: false);

    public static Reporting.Geometry.Rectangle TextBounds(RectangleF area, float dpi)
        => new(Unit.FromPixels(area.X, dpi), Unit.FromPixels(area.Y, dpi),
            Unit.FromPixels(area.Width, dpi), Unit.FromPixels(area.Height, dpi));
}
