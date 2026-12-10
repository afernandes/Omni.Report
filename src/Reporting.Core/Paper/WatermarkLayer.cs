namespace Reporting.Paper;

/// <summary>Drawing order relative to report content.</summary>
public enum WatermarkLayer
{
    /// <summary>After the paper background and before content.</summary>
    Background,
    /// <summary>After report content.</summary>
    Foreground
}
