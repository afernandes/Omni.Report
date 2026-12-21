using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;

namespace Reporting.Benchmarks;

internal static class ContainerDocument
{
    public static async Task<RenderedReport> CreateAsync(int count, SkiaRenderingContext surface)
    {
        var report = ReportBuilder.Create("Inventory")
            .Detail(detail => detail.Height(120)
                .Rectangle(frame => frame.Rectangle(inner => inner
                    .Text(t => t.Literal("Inventory ", r => r.Bold().Bookmark("Stock"))
                        .Literal("Catalog", r => r.Color(Color.Blue).Action(ElementAction.ToUrl("https://example.org/"))))
                    .Bounds(4, 4, 80, 12))
                    .Bounds(4, 4, 90, 24).CornerRadius(2))
                .Bounds(0, 0, 32, 98).CornerRadius(3).Angle(90)
                .Text(t => t.Literal("Back to stock", r => r.Action(ElementAction.ToBookmark("Stock"))))
                .Bounds(45, 5, 60, 10))
            .Build();
        var template = (await report.PaginateAsync()).Pages.Single();
        var icon = new Rectangle(0.Mm(), 0.Mm(), 8.Mm(), 6.Mm());
        surface.BeginPage(new PhysicalPageSetup(new PaperSize("Icon", icon.Width, icon.Height)));
        surface.DrawEllipse(icon, null, new BrushStyle(Color.Blue));
        surface.EndPage();
        var image = surface.GetPagePng(0);
        var pages = new RenderedPage[count];
        for (int index = 0; index < count; index++)
        {
            using var recorder = new RecordingRenderingContext(surface);
            recorder.DrawPage(PhysicalPageSetup.A4Portrait, page =>
                page.Container(new Rectangle(65.Mm(), 50.Mm(), 90.Mm(), 48.Mm()), 180, group =>
                    group.Context.DrawContainer(new Rectangle(3.Mm(), 3.Mm(), 84.Mm(), 42.Mm()), 180, local =>
                    {
                        local.DrawRectangle(new Rectangle(0.Mm(), 0.Mm(), 84.Mm(), 42.Mm()), null,
                            new BrushStyle(Color.White, Color.Blue, BackgroundGradientType.LeftRight));
                        local.DrawImage(image, new Rectangle(5.Mm(), 4.Mm(), 8.Mm(), 6.Mm()));
                        local.DrawPath(path => path.MoveTo(new(5.Mm(), 14.Mm())).LineTo(new(74.Mm(), 14.Mm())),
                            PenStyle.Default, null);
                        local.DrawText($"Package {index + 1}", new Rectangle(5.Mm(), 19.Mm(), 50.Mm(), 10.Mm()), TextStyle.Default);
                    }, 2.Mm()), 3.Mm()));
            var page = recorder.Pages.Single();
            pages[index] = new RenderedPage(index + 1, page.PageSetup, new(template.Primitives.Concat(page.Primitives)));
        }
        return new RenderedReport("Inventory", new(pages));
    }
}
