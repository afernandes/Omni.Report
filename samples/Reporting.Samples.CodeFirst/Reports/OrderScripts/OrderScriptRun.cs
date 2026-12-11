using Reporting.Expressions.Roslyn;
using Reporting.Expressions.Scripting;

namespace Reporting.Samples.CodeFirst.Reports.OrderScripts;

internal sealed class OrderScriptRun(IReportScriptRun lua, string financeSource, CancellationToken cancellationToken)
    : IReportScriptRun
{
    private RoslynCodeEvaluator? _finance;

    public object? Invoke(string name, object?[] arguments)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Only these entry points belong to the reviewed Finance module.
        if (name is "LineGross" or "DiscountShare" or "LineNet")
        {
            _finance ??= new RoslynCodeEvaluator(financeSource);
            return _finance.Invoke(name, arguments);
        }
        return lua.Invoke(name, arguments);
    }

    public void Dispose()
    {
        _finance?.Dispose();
        lua.Dispose();
    }
}
