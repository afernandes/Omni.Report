using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>A resolved span. The layout engine never interprets its value.</summary>
public sealed record InlineText(string Text, TextStyle Style, Color? BackgroundColor = null)
{
    /// <summary>One-based key into the owning block's navigation table. Zero inherits the block action.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int NavigationId { get; init; }
}
