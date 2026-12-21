namespace Reporting.Geometry;

/// <summary>Exact clockwise rotation for axis-aligned page content.</summary>
public static class QuarterTurn
{
    /// <summary>Whether a rectangular fragment remains axis-aligned after rotation.</summary>
    public static bool IsSupported(double angle) => angle is 0 or 90 or 180 or 270;

    /// <summary>Validates an axis-aligned clockwise orientation.</summary>
    public static double Validate(double angle) => IsSupported(angle)
        ? angle : throw new ArgumentOutOfRangeException(nameof(angle), "Expected 0, 90, 180 or 270 degrees.");

    /// <summary>Projects an untrimmed local fragment exactly, including offsets outside the block.</summary>
    public static Rectangle Project(Rectangle box, double angle, Rectangle local) => angle switch
    {
        0 => new(box.X + local.X, box.Y + local.Y, local.Width, local.Height),
        90 => new(box.Right - local.Bottom, box.Y + local.X, local.Height, local.Width),
        180 => new(box.Right - local.Right, box.Bottom - local.Bottom, local.Width, local.Height),
        270 => new(box.X + local.Y, box.Bottom - local.Right, local.Height, local.Width),
        _ => throw new ArgumentOutOfRangeException(nameof(angle))
    };
}
