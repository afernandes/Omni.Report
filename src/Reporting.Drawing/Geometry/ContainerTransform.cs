namespace Reporting.Geometry;

/// <summary>Maps local container coordinates to a fixed physical frame without rounding.</summary>
public readonly record struct ContainerTransform
{
    /// <summary>Creates a clockwise quarter-turn mapping.</summary>
    public ContainerTransform(Rectangle bounds, double angle)
    {
        Bounds = bounds;
        Angle = QuarterTurn.Validate(angle);
    }

    /// <summary>Physical frame in the destination coordinate system.</summary>
    public Rectangle Bounds { get; }

    /// <summary>Clockwise orientation in degrees.</summary>
    public double Angle { get; }

    /// <summary>Unrotated drawing area, starting at the local origin.</summary>
    public Rectangle LocalBounds => TextRotation.GetLocalBounds(Bounds, Angle);

    /// <summary>Projects a rectangle without clipping it.</summary>
    public Rectangle Project(Rectangle local) => QuarterTurn.Project(Bounds, Angle, local);

    /// <summary>Projects a point, including points outside the frame.</summary>
    public Point Project(Point local) => Project(new Rectangle(local.X, local.Y, Unit.Zero, Unit.Zero)).Location;

    /// <summary>Maps a destination point back into local coordinates.</summary>
    public Point Inverse(Point point) => QuarterTurn.Project(LocalBounds, (360 - Angle) % 360,
        new Rectangle(point.X - Bounds.X, point.Y - Bounds.Y, Unit.Zero, Unit.Zero)).Location;

    /// <summary>Combines a nested frame with this mapping.</summary>
    public ContainerTransform Compose(ContainerTransform child) =>
        new(Project(child.Bounds), (Angle + child.Angle) % 360);
}
