namespace Reporting.Layout;

/// <summary>Labels for the available band occurrences and the result for the selected occurrence.</summary>
public sealed record ExpressionTestResult(IReadOnlyList<string> Records, string? Value, bool EmptyRegion, bool IsLimited)
{
    /// <summary>True when the selected source has only schema-based sample values.</summary>
    public bool IsSimulated { get; init; }
}
