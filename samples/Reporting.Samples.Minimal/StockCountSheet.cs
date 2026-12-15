using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Samples.Minimal;

internal static class StockCountSheet
{
    public static void Draw(IRenderingContext canvas)
    {
        var ink = Color.FromRgb(28, 48, 60);
        var title = new TextStyle(new Font("Arial", 22, FontStyle.Bold), ink);
        var label = new TextStyle(new Font("Arial", 11, FontStyle.Bold), ink);
        var body = new TextStyle(new Font("Arial", 11), ink);
        var rule = new PenStyle(ink, Unit.FromPoint(0.6));
        var headerFill = new BrushStyle(Color.FromRgb(230, 238, 240));
        string[] items = ["Thermal rolls", "Shipping labels", "Packing tape"];

        canvas.BeginPage(PhysicalPageSetup.A4Portrait);
        try
        {
            canvas.DrawText("Stock count sheet", BoundsInMillimeters(20, 20, 170, 13), title);
            canvas.DrawText("Central warehouse / Aisle B", BoundsInMillimeters(20, 37, 170, 8), body);

            canvas.DrawRectangle(BoundsInMillimeters(20, 54, 170, 12), rule, headerFill);
            canvas.DrawText("Item", BoundsInMillimeters(24, 57, 112, 7), label);
            canvas.DrawText("Counted units", BoundsInMillimeters(145, 57, 41, 7), label);

            int rowTop = 66;
            foreach (string item in items)
            {
                canvas.DrawText(item, BoundsInMillimeters(24, rowTop + 4, 112, 8), body);
                canvas.DrawRectangle(BoundsInMillimeters(145, rowTop + 3, 41, 9), rule, fill: null);
                rowTop += 15;
                canvas.DrawLine(new Point(Unit.FromMm(20), Unit.FromMm(rowTop)),
                    new Point(Unit.FromMm(190), Unit.FromMm(rowTop)), rule);
            }
        }
        finally
        {
            canvas.EndPage();
        }
    }

    private static Rectangle BoundsInMillimeters(int x, int y, int width, int height)
        => new(Unit.FromMm(x), Unit.FromMm(y), Unit.FromMm(width), Unit.FromMm(height));
}
