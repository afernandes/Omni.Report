using Reporting.Geometry;
using Reporting.Rendering.Fluent;

namespace Reporting.Rendering;

/// <summary>Local drawing frames with automatic clipping and restoration.</summary>
public static class CanvasContainerExtensions
{
    /// <summary>Draws into a fixed frame in local coordinates, in clockwise quarter turns.</summary>
    public static void DrawContainer(this IRenderingContext context, Rectangle bounds, double angle,
        Action<IRenderingContext> draw, Unit cornerRadius = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(draw);
        if (context is not IClippingRenderingContext)
            throw new NotSupportedException("Drawing a container requires nested clipping support.");

        var frame = new ContainerTransform(bounds, angle);
        context.PushClip(bounds, cornerRadius);
        try
        {
            using var local = new ContainerContext(context, frame);
            draw(local);
        }
        finally
        {
            context.PopClip();
        }
    }

    /// <summary>Draws fluent page operations relative to a clipped local frame.</summary>
    public static void Container(this CanvasPage page, Rectangle bounds, double angle,
        Action<CanvasPage> draw, Unit cornerRadius = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(draw);
        page.Context.DrawContainer(bounds, angle, context =>
        {
            var local = new CanvasPage(context, page.Setup);
            try
            {
                draw(local);
            }
            finally
            {
                local.Close();
            }
        }, cornerRadius);
    }
}
