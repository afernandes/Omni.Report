namespace Reporting.Layout.Analysis;

/// <summary>Inspect immutable definitions without executing queries or scripts.</summary>
public interface IReportAnalyzer
{
    /// <summary>Returns issues for the supplied snapshot.</summary>
    IEnumerable<ReportIssue> Analyze(ReportDefinition report, CancellationToken cancellationToken = default);
}
