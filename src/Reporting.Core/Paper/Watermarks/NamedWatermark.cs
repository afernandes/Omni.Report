namespace Reporting.Paper;

/// <summary>A report-local watermark with optional page-time bindings.</summary>
public sealed record NamedWatermark(string Name, PageWatermark Appearance)
{
    /// <summary>Overrides the activation flag.</summary>
    public string? EnabledExpression { get; init; }
    /// <summary>Replaces the text while retaining the configured typography.</summary>
    public string? TextExpression { get; init; }
    /// <summary>Selects an embedded image by key, never a path or URL.</summary>
    public string? ImageKeyExpression { get; init; }
}
