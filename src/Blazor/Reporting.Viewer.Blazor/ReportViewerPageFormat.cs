namespace Reporting.Viewer.Blazor;

/// <summary>Presentation of an individual page in the report viewer.</summary>
public enum ReportViewerPageFormat
{
    /// <summary>Inline vector graphics with selectable text.</summary>
    Svg,

    /// <summary>A raster image rendered with Skia.</summary>
    Png
}
