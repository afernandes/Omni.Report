namespace Reporting.Expressions.Scripting;

/// <summary>Creates a report-scoped resolver for an immutable definition at the host's trust boundary.</summary>
public interface IReportScriptExecutionHost
{
    /// <summary>Evaluates the host policy for this definition and creates a disposable execution.</summary>
    IReportScriptRun Open(ReportDefinition definition, CancellationToken cancellationToken);
}
