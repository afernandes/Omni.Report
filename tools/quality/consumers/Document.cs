using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering.Fluent;
using Reporting.Rendering;
using Reporting.Samples.Minimal;
using Reporting.Styling;

using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
DispatchNote.Draw(recorder);
StockCountSheet.Draw(recorder);
RenderedReportFile.Save(recorder.ToRenderedReport("Inventory"), args[0]);

using var rich = new RecordingRenderingContext(new AverageWidthTextMeasurer());
foreach (var id in new[] { "101", "102" })
{
    rich.DrawPage(PhysicalPageSetup.A4Portrait, page =>
    {
        var block = page.MeasureFormattedText(text =>
            text.At(10, 15).Width(120).Literal("Order ").Literal(id, run => run.Bold().Color(Color.Blue)));
        block.Draw(page.Context);
        page.Container(new Rectangle(140.Mm(), 110.Mm(), 35.Mm(), 80.Mm()), 90, group =>
            group.Context.DrawContainer(new Rectangle(1.Mm(), 1.Mm(), 74.Mm(), 30.Mm()), 180, local =>
                local.DrawText("Container " + id, new Rectangle(2.Mm(), 3.Mm(), 55.Mm(), 10.Mm()), TextStyle.Default)));
        for (int i = 0; i < 12; i++)
        {
            page.Context.DrawRectangle(new Rectangle((10 + 2 * i).Mm(), 180.Mm(), 1.Mm(), 8.Mm()),
                null, new BrushStyle(Color.Blue));
        }
        page.Text("Diagonal", text => text.At(10, 100).Size(60, 60).Center().Angle(35.5));
        foreach (int angle in new[] { 0, 90, 180, 270 })
        {
            page.Text($"Axis {angle}", text => text.At(10 + angle / 3, 40).Size(25, 50).Angle(angle));
        }
    });
}
var original = rich.ToRenderedReport("Orders");
RenderedReportFile.Save(original, args[1]);
using var package = RenderedReportFile.OpenPackage(args[1], new RepDocLimits { MaxMaterializedBytes = 1 });
package.Validate();
using var pages = package.OpenPages([1, 0, 1]);
if (package.CanMaterialize(0, 2) || pages.Count != 3 ||
    pages[0] != original.Pages[1] || pages[1] != original.Pages[0] || pages[2] != original.Pages[1] ||
    pages[0].Primitives.OfType<DrawTextPrimitive>().Single(t => t.Lines.Count > 0).Lines.Single().Fragments.Count < 2 ||
    new ReportTextSearch("Order 102").Find(package).SelectMany(batch => batch.Matches).Single().PageIndex != 1)
{
    throw new InvalidDataException("Indexed rich text did not round-trip.");
}
