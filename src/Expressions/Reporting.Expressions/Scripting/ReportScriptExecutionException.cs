namespace Reporting.Expressions.Scripting;

/// <summary>A script failure with a stable message that UI hosts can translate.</summary>
public sealed class ReportScriptExecutionException(string message, string? diagnostic = null) : Exception(message)
{
    /// <summary>Optional provider detail for the author.</summary>
    public string? Diagnostic { get; } = diagnostic;

    /// <summary>Finds the script failure wrapped by an expression or layout exception.</summary>
    public static ReportScriptExecutionException? Find(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is ReportScriptExecutionException failure) return failure;
        }
        return null;
    }
}
