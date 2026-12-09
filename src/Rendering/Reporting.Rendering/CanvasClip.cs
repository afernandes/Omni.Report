using Reporting.Geometry;

namespace Reporting.Rendering;

/// <summary>An absolute, optionally rounded rectangle intersected with the current canvas clip.</summary>
public readonly record struct CanvasClip(Rectangle Bounds, Unit CornerRadius);
