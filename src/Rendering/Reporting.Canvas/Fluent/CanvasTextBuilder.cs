using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Configures one text run. Individual options override the current style in call order.</summary>
public sealed class CanvasTextBuilder : CanvasBoxBuilder<CanvasTextBuilder>
{
    internal CanvasTextBuilder() { }
    internal TextStyle TextStyle { get; private set; } = TextStyle.Default;

    /// <summary>Rotates the text clockwise by a finite angle in [0, 360) degrees.</summary>
    public CanvasTextBuilder Angle(double angle)
    {
        TextStyle = TextStyle with { Angle = angle };
        return this;
    }

    /// <summary>Applies a complete text style, including alignment, padding and wrapping.</summary>
    public CanvasTextBuilder Style(TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        TextStyle = style;
        return this;
    }

    /// <summary>Sets the font family, size in points and optional font attributes.</summary>
    public CanvasTextBuilder Font(string family, double size, FontStyle style = FontStyle.Regular) =>
        Style(TextStyle.WithFont(new Font(family, size, style)));

    /// <summary>Sets the foreground color.</summary>
    public CanvasTextBuilder Color(Color color) => Style(TextStyle.WithColor(color));

    /// <summary>Centers text horizontally within the box.</summary>
    public CanvasTextBuilder Center() => Style(TextStyle with { HorizontalAlignment = HorizontalAlignment.Center });

    /// <summary>Aligns text to the right edge of the box.</summary>
    public CanvasTextBuilder AlignRight() => Style(TextStyle with { HorizontalAlignment = HorizontalAlignment.Right });
}
