namespace Reporting.Rendering;

/// <summary>A destination able to retain a logical text block and its physical lines.</summary>
public interface IComposedTextContext : IRenderingContext
{
    /// <summary>Accepts a measured block without reflow.</summary>
    void DrawFormattedText(CanvasTextBlock block);
}
