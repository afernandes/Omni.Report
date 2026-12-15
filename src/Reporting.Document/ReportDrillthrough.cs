namespace Reporting.Layout;

/// <summary>A host-resolved detail report and the source values identifying its records.</summary>
public sealed record ReportDrillthrough(string ReportName, IReadOnlyDictionary<string, object?> Parameters);
