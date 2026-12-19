namespace Reporting.Data;

/// <summary>Ordered scalar expression evaluated in the visible detail record's context.</summary>
public sealed record AnalysisColumn(string Title, string Expression,
    AnalysisValueType Type = AnalysisValueType.Auto, string? Format = null);
