namespace Reporting.Paper;

/// <summary>Text orientation in page coordinates.</summary>
public enum WatermarkRotation
{
    /// <summary>Left to right with an unrotated baseline.</summary>
    Horizontal,
    /// <summary>Rotated 90 degrees counterclockwise.</summary>
    Vertical,
    /// <summary>Ascending diagonal following the area's aspect ratio.</summary>
    ForwardDiagonal,
    /// <summary>Descending diagonal following the area's aspect ratio.</summary>
    BackwardDiagonal,
    /// <summary>Use the clockwise angle in degrees.</summary>
    Custom
}
