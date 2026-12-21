using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Projects a local gradient into the physical frame.</summary>
public static class ContainerBrush
{
    /// <summary>Rotates the direction and preserves start and end colors.</summary>
    public static BrushStyle? Rotate(this BrushStyle? fill, double angle)
    {
        if (angle == 0 || fill is not { HasGradient: true } || fill.Gradient == BackgroundGradientType.Center)
            return fill;
        if (fill.Gradient is BackgroundGradientType.Angled or BackgroundGradientType.Split or BackgroundGradientType.Reflected)
            return fill with { GradientAngle = (fill.GradientAngle % 360 + (int)angle + 360) % 360 };

        bool diagonal = fill.Gradient is BackgroundGradientType.DiagonalLeft or BackgroundGradientType.DiagonalRight;
        int turn = (int)angle / 90 + (fill.Gradient is BackgroundGradientType.TopBottom or BackgroundGradientType.DiagonalRight ? 1 : 0);
        var direction = diagonal
            ? (turn % 2 == 0 ? BackgroundGradientType.DiagonalLeft : BackgroundGradientType.DiagonalRight)
            : (turn % 2 == 0 ? BackgroundGradientType.LeftRight : BackgroundGradientType.TopBottom);
        return turn is 2 or 3
            ? new BrushStyle(fill.GradientEndColor!.Value, fill.Color, direction)
            : fill with { Gradient = direction };
    }
}
