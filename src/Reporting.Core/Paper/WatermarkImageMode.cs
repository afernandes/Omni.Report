namespace Reporting.Paper;

/// <summary>Sizing and default placement for embedded images.</summary>
public enum WatermarkImageMode
{
    /// <summary>Original physical size, anchored at the upper left.</summary>
    Normal,
    /// <summary>Original physical size, centered.</summary>
    Center,
    /// <summary>Fill the selected area independently in both dimensions.</summary>
    Stretch,
    /// <summary>Fit within the selected area while preserving the aspect ratio.</summary>
    Zoom,
    /// <summary>Repeat the image at its original physical size.</summary>
    Tile
}
