namespace Reporting.Paper;

/// <summary>Common drawing properties of a watermark decoration.</summary>
public abstract record WatermarkPart
{
    /// <summary>Controls visibility independently of the other decoration.</summary>
    public bool Enabled { get; init; } = true;
    /// <summary>Draws this decoration before or after page content.</summary>
    public WatermarkLayer Layer { get; init; }

    private readonly double _opacity = 0.25;
    private readonly double _angle;

    /// <summary>Opacity from zero (invisible) to one (opaque).</summary>
    public double Opacity
    {
        get => _opacity;
        init => _opacity = value is >= 0 and <= 1 ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Opacity must be between zero and one.");
    }

    /// <summary>Clockwise rotation around the center, in degrees.</summary>
    public double Angle
    {
        get => _angle;
        init => _angle = double.IsFinite(value) ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "The angle must be finite.");
    }
}
