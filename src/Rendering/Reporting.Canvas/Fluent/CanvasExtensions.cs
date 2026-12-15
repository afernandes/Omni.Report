using Reporting.Paper;

namespace Reporting.Rendering.Fluent;

/// <summary>Fluent page authoring on an existing rendering context.</summary>
public static class CanvasExtensions
{
    /// <summary>Opens a page, draws synchronously, and ends the page even if drawing fails.
    /// The caller owns the context. A failed callback can leave a partially drawn page.</summary>
    public static void DrawPage(this IRenderingContext context, PhysicalPageSetup setup, Action<CanvasPage> draw)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(draw);

        var page = new CanvasPage(context, setup);
        context.BeginPage(setup);
        try
        {
            draw(page);
        }
        finally
        {
            page.Close();
            context.EndPage();
        }
    }
}
