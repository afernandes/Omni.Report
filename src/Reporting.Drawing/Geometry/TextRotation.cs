namespace Reporting.Geometry;

/// <summary>Maps a local text rectangle into an unchanged physical box, clockwise in page coordinates.</summary>
public readonly record struct TextRotation
{
    /// <summary>Local-to-page transform in thousandths of an inch.</summary>
    public RotationTransform Transform { get; }

    /// <summary>Nearest whole-unit local origin. Renderers use the unrounded transform.</summary>
    public Point Origin => new(new Unit(checked((int)Math.Round(Transform.Offset.X))),
        new Unit(checked((int)Math.Round(Transform.Offset.Y))));

    /// <summary>Bounds for wrapping, clipping and alignment before rotation.</summary>
    public Rectangle LocalBounds { get; }

    /// <summary>Whether the angle is a finite clockwise angle in one turn.</summary>
    public static bool IsSupported(double angle) => angle is >= 0 and < 360;

    /// <summary>Rejects unsupported values without rounding or silently changing orientation.</summary>
    public static double Validate(double angle) => IsSupported(angle)
        ? angle
        : throw new ArgumentOutOfRangeException(nameof(angle), angle, "Text angle must be at least 0 and less than 360 degrees.");

    /// <summary>Gets the wrapping frame without computing a transform during measurement.</summary>
    public static Rectangle GetLocalBounds(Rectangle box, double angle) => Validate(angle) is 90 or 270
        ? new Rectangle(Unit.Zero, Unit.Zero, box.Height, box.Width)
        : new Rectangle(Unit.Zero, Unit.Zero, box.Width, box.Height);

    /// <summary>Computes rotation without rounding half-unit centers.</summary>
    public TextRotation(Rectangle box, double angle)
    {
        LocalBounds = GetLocalBounds(box, angle);
        Transform = new RotationTransform(angle, LocalBounds.Width.Mils / 2d, LocalBounds.Height.Mils / 2d,
            box.X.Mils + box.Width.Mils / 2d, box.Y.Mils + box.Height.Mils / 2d);
    }
}
