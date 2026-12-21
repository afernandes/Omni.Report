using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Text appearance, alignment and spacing used by a drawing context.</summary>
/// <param name="Font">Family, size and style attributes.</param>
/// <param name="ForeColor">Colour the glyphs are painted in.</param>
/// <param name="HorizontalAlignment">Placement across the box.</param>
/// <param name="VerticalAlignment">Placement down the box.</param>
/// <param name="WordWrap">Whether long text wraps to further lines instead of overflowing on one.</param>
/// <param name="Padding">Space between the box edges and the text.</param>
public sealed record TextStyle(
    Font Font,
    Color ForeColor,
    HorizontalAlignment HorizontalAlignment = HorizontalAlignment.Left,
    VerticalAlignment VerticalAlignment = VerticalAlignment.Top,
    bool WordWrap = true,
    Thickness Padding = default)
{
    private readonly double _angle;

    /// <summary>Clockwise text orientation inside the original drawing bounds.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double Angle
    {
        get => _angle;
        init => _angle = TextRotation.Validate(value);
    }

    /// <summary>Maps a measured line box to its physical dimensions after rotation.</summary>
    public Size PhysicalSize(Size measured)
    {
        if (Angle is 0 or 180) return measured;
        if (Angle is 90 or 270) return new Size(measured.Height, measured.Width);
        var transform = new RotationTransform(Angle, 0, 0, 0, 0);
        var extent = transform.Extent(measured.Width.Mils, measured.Height.Mils);
        return new Size(new Unit(checked((int)Math.Ceiling(extent.Width))),
            new Unit(checked((int)Math.Ceiling(extent.Height))));
    }

    /// <summary>Black text in the default font.</summary>
    public static readonly TextStyle Default = new(Font.Default, Color.Black);

    /// <summary>A copy using a different font.</summary>
    public TextStyle WithFont(Font font) => this with { Font = font };

    /// <summary>A copy using a different foreground colour.</summary>
    public TextStyle WithColor(Color color) => this with { ForeColor = color };
}
