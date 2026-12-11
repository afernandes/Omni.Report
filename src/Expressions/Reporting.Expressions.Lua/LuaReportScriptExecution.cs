using Reporting.Expressions.Scripting;

namespace Reporting.Expressions.Lua;

/// <summary>Opt-in executor for Lua v1. The policy is evaluated against the current definition on every run.</summary>
public sealed class LuaReportScriptExecution : IReportScriptExecutionHost
{
    private readonly string _workerPath;
    private readonly Func<ReportDefinition, bool> _authorize;
    private readonly SemaphoreSlim _capacity;

    /// <summary>Configures a worker deployment, a per-definition policy and a concurrency limit.</summary>
    public LuaReportScriptExecution(string workerPath, Func<ReportDefinition, bool> authorize, int maxWorkers = 4)
    {
        if (!Path.IsPathFullyQualified(workerPath))
            throw new ArgumentException("An absolute path to the worker assembly is required.", nameof(workerPath));
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWorkers, 1);
        _workerPath = workerPath;
        _authorize = authorize ?? throw new ArgumentNullException(nameof(authorize));
        _capacity = new SemaphoreSlim(maxWorkers);
    }

    /// <inheritdoc/>
    public IReportScriptRun Open(ReportDefinition definition, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new LuaReportScriptRun(definition, _authorize(definition), _workerPath, _capacity, cancellationToken);
    }
}
