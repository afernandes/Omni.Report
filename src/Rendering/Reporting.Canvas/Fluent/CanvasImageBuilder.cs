using Reporting.Elements;

namespace Reporting.Rendering.Fluent;

/// <summary>Positions an encoded image and selects how to fit it into its box.</summary>
public sealed class CanvasImageBuilder : CanvasBoxBuilder<CanvasImageBuilder>
{
    internal CanvasImageBuilder() { }
    internal ImageSizing ImageSizing { get; private set; } = ImageSizing.Fit;

    /// <summary>Sets the sizing mode passed to the renderer. The default is Fit.</summary>
    public CanvasImageBuilder Sizing(ImageSizing sizing)
    {
        ImageSizing = sizing;
        return this;
    }
}
