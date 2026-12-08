namespace Reporting.Viewer.Blazor;

/// <summary>How the viewer sizes the current page inside its available reading area.</summary>
public enum ReportViewerZoomMode
{
    /// <summary>Display the page at the selected percentage.</summary>
    Manual,

    /// <summary>Use the available width, allowing vertical scrolling.</summary>
    FitWidth,

    /// <summary>Show the entire page within the available width and height.</summary>
    FitPage
}
