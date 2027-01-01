using Reporting.Layout;
using Reporting.Paper;

namespace Reporting.Viewer.Blazor;

/// <summary>Renders the chosen output independently of cached screen thumbnails.</summary>
public static class PageFormPreview
{
    /// <summary>Creates a thumbnail for one operation.</summary>
    public static byte[] Render(RenderedPage page, bool printing, PaperMode mode)
    {
        var destination = printing ? PageFormDestination.Print : PageFormDestination.Export;
        var include = page.PageSetup.Form?.Includes(destination,
            printing ? mode : PaperMode.UseDocumentSettings) == true && mode != PaperMode.PreprintedPaper;
        var setup = page.ResolvePageSetup();
        if (setup.PageWidth.Mils <= 0 || setup.PageHeight.Mils <= 0)
            throw new InvalidOperationException("Invalid thumbnail page size.");
        float dpi = 360000f / Math.Max(setup.PageWidth.Mils, setup.PageHeight.Mils);
        return BrowserReportOutput.Default.RenderPng(
            page.ForPaper(include ? PaperMode.PlainPaper : PaperMode.PreprintedPaper), dpi).Png;
    }
}
