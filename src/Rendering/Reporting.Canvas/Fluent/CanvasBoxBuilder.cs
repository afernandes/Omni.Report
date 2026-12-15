using Reporting.Geometry;

namespace Reporting.Rendering.Fluent;

/// <summary>Positions a text, shape or image in absolute page coordinates.</summary>
public abstract class CanvasBoxBuilder<TBuilder> where TBuilder : CanvasBoxBuilder<TBuilder>
{
    private protected CanvasBoxBuilder() { }

    internal Rectangle DrawingBounds { get; private set; }

    /// <summary>Sets the position and size from an existing rectangle.</summary>
    public TBuilder Bounds(Rectangle bounds)
    {
        DrawingBounds = bounds;
        return (TBuilder)this;
    }

    /// <summary>Positions the top-left corner in millimeters.</summary>
    public TBuilder At(double xMm, double yMm) => At(xMm.Mm(), yMm.Mm());

    /// <summary>Positions the top-left corner in physical units.</summary>
    public TBuilder At(Unit x, Unit y) => Bounds(DrawingBounds with { X = x, Y = y });

    /// <summary>Positions the top-left corner at the supplied point.</summary>
    public TBuilder At(Point point) => At(point.X, point.Y);

    /// <summary>Sets the width and height in millimeters.</summary>
    public TBuilder Size(double widthMm, double heightMm) => Size(widthMm.Mm(), heightMm.Mm());

    /// <summary>Sets the width and height in physical units.</summary>
    public TBuilder Size(Unit width, Unit height) => Bounds(DrawingBounds with { Width = width, Height = height });

    /// <summary>Sets the extent, for example from a text measurement.</summary>
    public TBuilder Size(Size size) => Size(size.Width, size.Height);
}
