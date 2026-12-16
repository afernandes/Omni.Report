using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    private ViewerThumbnailCache? _thumbnails;

    private bool ThumbnailsEnabled => ResolvedOptions.ShowToolbar && ResolvedOptions.ShowThumbnails && PageCount > 1;

    private Task OpenPages() => OpenNavigationAsync(ViewerNavigationMode.Pages);

    private string GetThumbnail(int index)
    {
        _thumbnails ??= new ViewerThumbnailCache(_source switch
        {
            PreparedReport prepared => i => prepared.GetPage(i),
            RenderedReport rendered => i => rendered.Pages[i],
            _ => throw new InvalidOperationException("No active document.")
        }, PreviewRenderer ?? BrowserReportOutput.Default);
        return _thumbnails.Get(index);
    }

    private async Task ChoosePageAsync(int index)
    {
        _search.Reading = true;
        await GoToPageAsync(index);
        _returnToPage = true;
    }
}
