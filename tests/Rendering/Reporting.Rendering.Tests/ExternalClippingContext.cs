using Reporting.Geometry;

namespace Reporting.Rendering.Tests;

internal sealed class ExternalClippingContext : ExternalDrawingContext, IClippingRenderingContext
{
    public void PushClip(Rectangle bounds, Unit cornerRadius) => Recorder.PushClip(bounds, cornerRadius);
    public void PopClip() => Recorder.PopClip();
}
