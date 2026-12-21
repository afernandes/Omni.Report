using Reporting.Elements;

namespace Reporting.Rendering.Fluent;

/// <summary>Positions an encoded image and selects how to fit it into its box.</summary>
public sealed class CanvasImageBuilder : CanvasBoxBuilder<CanvasImageBuilder>
{
    internal double Rotation { get; private set; }

    /// <summary>Rotates the image clockwise in quarter turns.</summary>
    public CanvasImageBuilder Angle(double angle)
    {
        Rotation = Geometry.QuarterTurn.Validate(angle);
        return this;
    }

    internal CanvasImageBuilder() { }
    internal ImageSizing ImageSizing { get; private set; } = ImageSizing.Fit;

    /// <summary>Sets the sizing mode passed to the renderer. The default is Fit.</summary>
    public CanvasImageBuilder Sizing(ImageSizing sizing)
    {
        ImageSizing = sizing;
        return this;
    }
}
