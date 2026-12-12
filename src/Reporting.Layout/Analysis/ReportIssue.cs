namespace Reporting.Layout.Analysis;

/// <summary>Messages and recommendations are translation keys unless supplied by a provider.</summary>
public sealed record ReportIssue(string Code, IssueSeverity Severity, string Origin, string Message,
    string Recommendation, string? ElementId = null, string? Property = null,
    int? ScriptIndex = null, int Line = 1, int Column = 1);
