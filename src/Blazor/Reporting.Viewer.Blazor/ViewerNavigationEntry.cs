using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

internal sealed record ViewerNavigationEntry(PreparedReport? OwnedDocument, int PageIndex, int Section,
    ReportViewerZoomMode Mode, int ZoomPercent, ViewerSearchState Search);
