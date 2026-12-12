namespace Reporting.Layout.Analysis;

/// <summary>Impact on the prepared report.</summary>
public enum IssueSeverity
{
    /// <summary>Invalid definition.</summary>
    Error,
    /// <summary>Potential data loss or layout problem.</summary>
    Warning,
    /// <summary>Review recommended.</summary>
    Information
}
