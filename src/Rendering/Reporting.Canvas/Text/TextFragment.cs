using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Positioned UTF-16 interval in the logical text. Bounds are relative to the box.</summary>
public sealed record TextFragment(int Start, int Length, Rectangle Bounds, TextStyle Style, Color? BackgroundColor)
{
    /// <summary>One-based key into the owning block's navigation table. Zero inherits the block action.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int NavigationId { get; init; }
}
