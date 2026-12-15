using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.Minimal;

internal static class DispatchNote
{
    public static void Draw(IRenderingContext canvas)
    {
        canvas.DrawPage(PhysicalPageSetup.A4Portrait, page =>
        {
            page.Text("Dispatch note", text => text.At(20, 24).Size(120, 13).Font("Arial", 22, FontStyle.Bold));
            page.Text("DN-1042", text => text.At(140, 26).Size(50, 9).Font("Arial", 13).AlignRight());
            page.Context.DrawLine(new Point(20.Mm(), 43.Mm()), new Point(190.Mm(), 43.Mm()), PenStyle.Default);

            page.Text("Destination", text => text.At(20, 54).Size(60, 8).Font("Arial", 10, FontStyle.Bold));
            page.Text("Central warehouse", text => text.At(20, 64).Size(120, 10).Font("Arial", 14));
            page.Text("Shipping labels", text => text.At(20, 92).Size(120, 10).Font("Arial", 12));
            page.Text("12 boxes", text => text.At(140, 92).Size(50, 10).Font("Arial", 12).AlignRight());
        });
    }
}
