using System.Globalization;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.CanvasViewer;

public sealed class PackingSlipReport
{
    public int GenerationCount { get; private set; }

    public RenderedReport Create()
    {
        GenerationCount++;
        using var canvas = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        DrawSlip(canvas, "PS-1042", "Central warehouse", ("Shipping labels", 12), ("Packing tape", 6));
        DrawSlip(canvas, "PS-1043", "West warehouse", ("Archive boxes", 24), ("Document sleeves", 10));
        return canvas.ToRenderedReport("packing-slips");
    }

    private static void DrawSlip(IRenderingContext canvas, string reference, string destination,
        params (string Item, int Quantity)[] items)
    {
        canvas.DrawPage(new PageSetup(PaperSize.A5), page =>
        {
            var ink = Color.FromRgb(29, 48, 59);
            var accent = Color.FromRgb(33, 105, 106);
            var label = new TextStyle(new Font("Arial", 9, FontStyle.Bold), accent);
            var rightLabel = label with { HorizontalAlignment = HorizontalAlignment.Right };
            var itemStyle = new TextStyle(new Font("Arial", 12), ink);
            var quantityStyle = itemStyle with { HorizontalAlignment = HorizontalAlignment.Right };
            var itemColumn = new CanvasColumn(16, 104);
            var quantityColumn = new CanvasColumn(104, 132);

            page.Text("Packing slip", text => text.At(16, 18).Size(83, 13).Font("Arial", 23, FontStyle.Bold).Color(ink));
            page.Text(reference, quantityColumn.At(21, 8), rightLabel);
            page.Context.DrawLine(new Point(16.Mm(), 36.Mm()), new Point(132.Mm(), 36.Mm()),
                new PenStyle(accent, 1.Pt()));

            page.Text("SHIP TO", itemColumn.At(46, 6), label);
            page.Text(destination, itemColumn.At(54, 9), itemStyle);
            page.Text("ITEM", itemColumn.At(80, 7), label);
            page.Text("QTY", quantityColumn.At(80, 7), rightLabel);

            var y = 92;
            foreach (var (item, quantity) in items)
            {
                page.Text(item, itemColumn.At(y, 9), itemStyle);
                page.Text(quantity.ToString(CultureInfo.InvariantCulture), quantityColumn.At(y, 9), quantityStyle);
                y += 11;
            }
        });
    }
}
