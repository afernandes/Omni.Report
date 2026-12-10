namespace Reporting.Paper;

/// <summary>Independent image and text decorations, composed once on each physical page.</summary>
public sealed record PageWatermark
{
    /// <summary>Toggles both decorations without clearing their settings.</summary>
    public bool Enabled { get; init; } = true;
    /// <summary>The rectangle used for positioning and clipping.</summary>
    public WatermarkArea Area { get; init; }
    /// <summary>The optional text, painted after the image on the same layer.</summary>
    public WatermarkText? Text { get; init; }
    /// <summary>The optional embedded image.</summary>
    public WatermarkImage? Image { get; init; }
}
