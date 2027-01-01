namespace Reporting.Viewer.Blazor;

/// <summary>Configuration for the <see cref="ReportViewer"/> component.</summary>
public sealed record ReportViewerOptions
{
    /// <summary>Page presentation used for the preview. Defaults to selectable inline SVG.</summary>
    public ReportViewerPageFormat PageFormat { get; init; } = ReportViewerPageFormat.Svg;

    /// <summary>Base display density and pixel density used by the Skia renderer that produces the page bitmaps.
    /// 96 dpi matches the typical browser scaling and keeps page images reasonably-sized;
    /// 144 / 192 give crisper rendering at the cost of bandwidth.</summary>
    public float RenderDpi { get; init; } = 96f;

    /// <summary>Extra raster resolution on high-density displays. Does not affect physical page size.</summary>
    public double RasterScale { get; init; } = 1;

    /// <summary>Initial zoom level in percent (100 = 1:1 pixels). Min 25, max 400.</summary>
    public int InitialZoomPercent { get; init; } = 100;

    /// <summary>Initial page sizing mode. Manual preserves the configured initial percentage.</summary>
    public ReportViewerZoomMode InitialZoomMode { get; init; } = ReportViewerZoomMode.Manual;

    /// <summary>Allowed zoom presets shown on the toolbar dropdown.</summary>
    public int[] ZoomPresets { get; init; } = [25, 50, 75, 100, 125, 150, 200, 300, 400];

    /// <summary>Show the toolbar (navigation, zoom, export, print). Default true.</summary>
    public bool ShowToolbar { get; init; } = true;

    /// <summary>Enable document text search and the scoped find shortcut.</summary>
    public bool ShowSearch { get; init; } = true;

    /// <summary>Offer on-demand page thumbnails for multi-page documents.</summary>
    public bool ShowThumbnails { get; init; } = true;

    /// <summary>Use the compact section selector instead of the navigation panel.</summary>
    public bool UseCompactSectionPicker { get; init; }

    /// <summary>Show the page selector input. Default true.</summary>
    public bool ShowPageSelector { get; init; } = true;

    /// <summary>Show the export buttons (PDF / XLSX). Default true.</summary>
    public bool ShowExport { get; init; } = true;

    /// <summary>Prompt for a one-time paper override when the selection contains a form.</summary>
    public bool AllowPaperSelection { get; init; } = true;

    /// <summary>Offer registered Word, HTML and SVG exporters in the toolbar.</summary>
    public bool ShowAdditionalExports { get; init; }

    /// <summary>Shows the print button. Without a configured printer or callback,
    /// the viewer opens the browser print dialog.</summary>
    public bool ShowPrint { get; init; } = true;

    /// <summary>Offer all pages, current page and a custom range for built-in output actions.</summary>
    public bool ShowOutputPageSelector { get; init; }

    public static readonly ReportViewerOptions Default = new();
}
