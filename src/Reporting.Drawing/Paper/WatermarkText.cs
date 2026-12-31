using Reporting.Styling;

namespace Reporting.Paper;

/// <summary>Literal text centered in the selected page area.</summary>
public sealed record WatermarkText([property: System.ComponentModel.Localizable(true)] string Value) : WatermarkPart
{
    /// <summary>Typeface, point size and font style.</summary>
    public Font Font { get; init; } = new("Arial", 48, FontStyle.Bold);
    /// <summary>Text color, whose alpha is multiplied by opacity.</summary>
    public Color Color { get; init; } = Color.Gray;
    /// <summary>Selects an orientation or uses the custom angle.</summary>
    public WatermarkRotation Rotation { get; init; } = WatermarkRotation.ForwardDiagonal;
}
