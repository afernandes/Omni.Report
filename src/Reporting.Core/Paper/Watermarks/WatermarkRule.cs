using System.Text.Json.Serialization;

namespace Reporting.Paper;

/// <summary>First match wins. A null name explicitly suppresses the page decoration.</summary>
public sealed record WatermarkRule(
    WatermarkPages Pages,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    string? Condition = null);
