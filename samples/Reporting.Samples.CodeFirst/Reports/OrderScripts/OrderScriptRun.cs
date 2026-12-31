using Reporting.Expressions.Roslyn;
using Reporting.Expressions.Scripting;

namespace Reporting.Samples.CodeFirst.Reports.OrderScripts;

internal sealed class OrderScriptRun(IReportScriptRun lua, string financeSource, CancellationToken cancellationToken)
    : IReportScriptRun
{
    private RoslynCodeEvaluator? _finance;

    public object? Invoke(string name, object?[] arguments) => InvokeCore(name, arguments, null);

    public object? Invoke(string name, object?[] arguments, Globalization.ReportMessages messages) =>
        InvokeCore(name, arguments, messages);

    private object? InvokeCore(string name, object?[] arguments, Globalization.ReportMessages? messages)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Only these entry points belong to the reviewed Finance module.
        if (name is "LineGross" or "DiscountShare" or "LineNet")
        {
            _finance ??= new RoslynCodeEvaluator(financeSource);
            return _finance.Invoke(name, arguments);
        }
        return messages is null ? lua.Invoke(name, arguments) : lua.Invoke(name, arguments, messages);
    }

    public void Dispose()
    {
        _finance?.Dispose();
        lua.Dispose();
    }
}
