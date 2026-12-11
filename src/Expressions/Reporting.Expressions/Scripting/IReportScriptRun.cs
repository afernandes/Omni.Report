namespace Reporting.Expressions.Scripting;

/// <summary>A single execution. Disposing it releases the worker and any held capacity.</summary>
public interface IReportScriptRun : IDisposable
{
    /// <summary>Evaluates a named report function with scalar arguments.</summary>
    object? Invoke(string name, object?[] arguments);
}
