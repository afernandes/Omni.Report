using Reporting.Expressions.Lua;
using Reporting.Expressions.Scripting;

namespace Reporting.Samples.CodeFirst.Reports.OrderScripts;

/// <summary>Sample-only policy. The host supplies exact definitions built from its own reviewed catalog.</summary>
public sealed class OrderScriptExecutionHost(Func<bool> enabled, params ReportDefinition[] trustedDefinitions)
    : IReportScriptExecutionHost
{
    private readonly LuaReportScriptExecution _lua = new(
        Path.Combine(AppContext.BaseDirectory, "Reporting.Expressions.Lua.Worker.dll"), _ => enabled());
    private readonly HashSet<ReportDefinition> _trustedDefinitions = [.. trustedDefinitions];

    public IReportScriptRun Open(ReportDefinition definition, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!definition.Scripts.Any(module => module.LanguageId == "CSharp"))
            return _lua.Open(definition, cancellationToken);
        if (!enabled())
            throw new ReportScriptExecutionException("Report script execution is disabled by the host.");
        if (!_trustedDefinitions.Contains(definition))
            throw new ReportScriptExecutionException("This report definition is not approved for C# execution.");

        var finance = definition.Scripts.Single(module => module.LanguageId == "CSharp" && module.Version == 1);
        return new OrderScriptRun(_lua.Open(definition, cancellationToken), finance.Source, cancellationToken);
    }
}
