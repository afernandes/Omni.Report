using Reporting.Geometry;

namespace Reporting.Rendering.Fluent;

/// <summary>A horizontal span reused across rows at explicit page coordinates.</summary>
/// <param name="Left">Absolute left edge of the column.</param>
/// <param name="Right">Absolute right edge of the column.</param>
public readonly record struct CanvasColumn(Unit Left, Unit Right)
{
    /// <summary>Defines a column by its absolute left and right edges in millimeters.</summary>
    public CanvasColumn(double leftMm, double rightMm) : this(leftMm.Mm(), rightMm.Mm()) { }

    /// <summary>Returns the rectangle at the supplied vertical position and height.</summary>
    public Rectangle At(Unit y, Unit height) => new(Left, y, Right - Left, height);

    /// <summary>Returns the rectangle at the supplied vertical position and height in millimeters.</summary>
    public Rectangle At(double yMm, double heightMm) => At(yMm.Mm(), heightMm.Mm());
}
