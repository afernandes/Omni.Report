namespace Reporting.Geometry;

/// <summary>Maps a local text rectangle into an unchanged physical box, clockwise in page coordinates.</summary>
public readonly record struct TextRotation
{
    /// <summary>Physical position of the local top-left corner.</summary>
    public Point Origin { get; }

    /// <summary>Bounds for wrapping, clipping and alignment before rotation.</summary>
    public Rectangle LocalBounds { get; }

    /// <summary>Whether the angle is an exact, supported clockwise quarter turn.</summary>
    public static bool IsSupported(double angle) => angle is 0 or 90 or 180 or 270;

    /// <summary>Rejects unsupported values without rounding or silently changing orientation.</summary>
    public static double Validate(double angle) => IsSupported(angle)
        ? angle
        : throw new ArgumentOutOfRangeException(nameof(angle), angle, "Text angle must be 0, 90, 180 or 270 degrees.");

    /// <summary>Computes rotation without rounding half-unit centers.</summary>
    public TextRotation(Rectangle box, double angle)
    {
        Origin = Validate(angle) switch
        {
            90 => new Point(box.Right, box.Y),
            180 => new Point(box.Right, box.Bottom),
            270 => new Point(box.X, box.Bottom),
            _ => box.Location
        };
        LocalBounds = angle is 90 or 270
            ? new Rectangle(Unit.Zero, Unit.Zero, box.Height, box.Width)
            : new Rectangle(Unit.Zero, Unit.Zero, box.Width, box.Height);
    }
}
