namespace Reporting.Rendering;

/// <summary>Declares support for nested clipping. Each push intersects the current region.
/// Each pop restores its predecessor, including after an exception in a Canvas callback.</summary>
public interface IClippingRenderingContext : IRenderingContext
{
    /// <summary>Requires an implementation instead of the optional no-op fallback.</summary>
    abstract void IRenderingContext.PushClip(Geometry.Rectangle bounds, Geometry.Unit cornerRadius);

    /// <summary>Requires restoration of the previous region.</summary>
    abstract void IRenderingContext.PopClip();
}
