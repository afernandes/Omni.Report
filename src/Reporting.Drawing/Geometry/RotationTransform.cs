namespace Reporting.Geometry;

/// <summary>Clockwise rigid transform in downward-positive coordinates. All distances use the same unit.</summary>
public readonly record struct RotationTransform
{
    private readonly double _cos;
    private readonly double _sin;

    /// <summary>Translation of the local origin in page coordinates.</summary>
    public (double X, double Y) Offset { get; }

    /// <summary>Maps a local pivot to a page pivot and rotates around it.</summary>
    public RotationTransform(double angle, double localX, double localY, double pageX, double pageY)
    {
        if (!double.IsFinite(angle)) throw new ArgumentOutOfRangeException(nameof(angle));
        (_sin, _cos) = (angle % 360) switch
        {
            0 => (0d, 1d),
            90 or -270 => (1d, 0d),
            180 or -180 => (0d, -1d),
            270 or -90 => (-1d, 0d),
            var degrees => Math.SinCos(degrees * (Math.PI / 180))
        };
        Offset = (pageX - localX * _cos + localY * _sin, pageY - localX * _sin - localY * _cos);
    }

    /// <summary>Maps a local point to page coordinates.</summary>
    public (double X, double Y) Project(double x, double y) =>
        (Offset.X + x * _cos - y * _sin, Offset.Y + x * _sin + y * _cos);

    /// <summary>Maps a page point back into local coordinates for hit testing.</summary>
    public (double X, double Y) Inverse(double x, double y)
    {
        x -= Offset.X;
        y -= Offset.Y;
        return (x * _cos + y * _sin, y * _cos - x * _sin);
    }

    /// <summary>Axis-aligned extent of all four corners, without rounding.</summary>
    public (double Width, double Height) Extent(double width, double height) =>
        (Math.Abs(width * _cos) + Math.Abs(height * _sin), Math.Abs(width * _sin) + Math.Abs(height * _cos));
}
