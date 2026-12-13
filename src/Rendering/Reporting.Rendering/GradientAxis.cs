using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Endpoints and stops shared by the rendering backends.</summary>
public readonly record struct GradientAxis(float X1, float Y1, float X2, float Y2)
{
    /// <summary>Projects the entire rectangle onto the gradient direction, including non-square bounds.</summary>
    public static GradientAxis Create(BrushStyle brush, float left, float top, float width, float height)
    {
        var x = left + width / 2;
        var y = top + height / 2;
        switch (brush.Gradient)
        {
            case BackgroundGradientType.LeftRight:
                return new(left, y, left + width, y);
            case BackgroundGradientType.DiagonalLeft:
                return new(left, top, left + width, top + height);
            case BackgroundGradientType.DiagonalRight:
                return new(left + width, top, left, top + height);
            case BackgroundGradientType.Angled:
            case BackgroundGradientType.Reflected:
            case BackgroundGradientType.Split:
                var (sin, cos) = Math.SinCos(brush.GradientAngle % 360 * Math.PI / 180);
                var radius = (Math.Abs(width * cos) + Math.Abs(height * sin)) / 2;
                var dx = (float)(radius * cos);
                var dy = (float)(radius * sin);
                return new(x - dx, y - dy, x + dx, y + dy);
            default:
                return new(x, top, x, top + height);
        }
    }

    /// <summary>Builds color stops in the backend's native color type.</summary>
    public static (T[] Colors, float[] Positions) Stops<T>(BackgroundGradientType type, T start, T end) =>
        type switch
        {
            BackgroundGradientType.Reflected => ([start, end, start], [0f, .5f, 1f]),
            BackgroundGradientType.Split => ([start, start, end, end], [0f, .49999f, .5f, 1f]),
            _ => ([start, end], [0f, 1f])
        };
}
