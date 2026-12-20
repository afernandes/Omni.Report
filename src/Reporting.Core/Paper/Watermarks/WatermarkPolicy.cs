using Reporting.Common;

namespace Reporting.Paper;

/// <summary>Report-local selection rules. Physical pages only need the resolved decoration.</summary>
public sealed record WatermarkPolicy
{
    /// <summary>Named decorations available to rules and groups.</summary>
    public EquatableArray<NamedWatermark> Marks { get; init; }
    /// <summary>Page overrides in descending priority.</summary>
    public EquatableArray<WatermarkRule> Rules { get; init; }
    /// <summary>Group name to watermark name, with the innermost active group taking precedence.</summary>
    public EquatableDictionary<string, string> Groups { get; init; }
    /// <summary>Image resources available to dynamic bindings.</summary>
    public EquatableDictionary<string, WatermarkImage> Images { get; init; }
    /// <summary>Optional named fallback ahead of the fixed page decoration.</summary>
    public string? DefaultName { get; init; }
}
