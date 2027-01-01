using SkiaSharp;

namespace Reporting.Samples.CodeFirst.Reports;

internal static class DeliveryFormArtwork
{
    // The artwork represents the physical A4 sheet. All coordinates below are millimeters.
    public static byte[] Create()
    {
        using var bitmap = new SKBitmap(2970, 2100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.Scale(10);
        using var paint = new SKPaint { IsAntialias = true };
        using var font = new SKFont(SKTypeface.Default);
        var navy = SKColor.Parse("#16364B");
        var teal = SKColor.Parse("#08766E");
        var line = SKColor.Parse("#B6CDCF");

        void Box(float x, float y, float width, float height, SKColor color)
        {
            paint.Color = color;
            canvas.DrawRect(x, y, width, height, paint);
        }

        void Caption(string text, float x, float y, float size, SKColor color)
        {
            paint.Color = color;
            font.Size = size;
            canvas.DrawText(text, x, y, SKTextAlign.Left, font, paint);
        }

        Box(15, 12, 267, 23, navy);
        Box(21, 18, 4, 11, SKColors.White);
        Box(27, 18, 4, 7, SKColors.White);
        Box(27, 27, 4, 2, SKColors.White);
        Caption("NORTHLINE   /   FREIGHT", 37, 25.5f, 5, SKColors.White);
        Caption("DELIVERY NOTE", 218, 25.5f, 6, SKColors.White);
        Box(15, 35, 267, 1, teal);
        Box(15, 44, 267, 34, SKColor.Parse("#EDF6F5"));
        Caption("DELIVER TO", 22, 53, 3.5f, teal);
        Caption("REFERENCE", 200, 53, 3.5f, teal);
        Caption("DISPATCH ROUTE", 22, 94, 3.5f, teal);
        Caption("DECLARED VALUE   /   USD", 200, 94, 3.5f, teal);
        Box(15, 117, 267, .3f, line);
        Caption("TRACKING", 22, 129, 3.5f, teal);
        Caption("RECEIVED BY", 162, 129, 3.5f, teal);
        Box(162, 160, 113, .3f, line);
        Caption("Signature and date", 162, 167, 3.3f, navy);
        Box(15, 182, 267, .4f, teal);
        Caption("NORTHLINE   /   OPERATIONS", 15, 190, 3.2f, navy);
        Caption("FORM  43     •     A4", 254, 190, 3.2f, navy);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }
}
