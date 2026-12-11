using NCalc;

namespace Reporting.Expressions;

/// <summary>Examines only the scope argument of scoped aggregate and positional functions.</summary>
internal static class LayoutAggregateScope
{
    internal static bool ReadsOutsideAggregate(LogicalExpression root, string reference)
        => Nodes(root, skipAggregateValues: true).OfType<Identifier>().Any(id => id.Name == reference);

    internal static bool RequiresPlacement(LogicalExpression root, Func<string, string?> parameterScope)
    {
        foreach (var call in Nodes(root, skipAggregateValues: false).OfType<Function>())
        {
            var index = call.Identifier.Name.ToUpperInvariant() switch
            {
                "ROWNUMBER" or "COUNTROWS" => 0,
                "RUNNINGVALUE" => 2,
                "PREVIOUS" => 1,
                _ when ExpressionEvaluator.IsAggregateFunction(call.Identifier.Name) => 1,
                _ => -1
            };
            if (index < 0 || index >= call.Parameters.Count) continue;
            var scope = call.Parameters[index] switch
            {
                ValueExpression literal => literal.Value?.ToString() ?? "Report",
                Identifier id when id.Name.StartsWith("Parameters.", StringComparison.Ordinal) => parameterScope(id.Name[11..]),
                _ => null
            };
            if (scope is null || string.Equals(scope, "Page", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static IEnumerable<LogicalExpression> Nodes(LogicalExpression root, bool skipAggregateValues)
    {
        var pending = new Stack<LogicalExpression>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            yield return node;
            switch (node)
            {
                case Function call:
                    int start = skipAggregateValues && ExpressionEvaluator.IsAggregateFunction(call.Identifier.Name) ? 1 : 0;
                    for (int i = start; i < call.Parameters.Count; i++) pending.Push(call.Parameters[i]);
                    break;
                case BinaryExpression binary:
                    pending.Push(binary.LeftExpression);
                    pending.Push(binary.RightExpression);
                    break;
                case TernaryExpression ternary:
                    pending.Push(ternary.LeftExpression);
                    pending.Push(ternary.MiddleExpression);
                    pending.Push(ternary.RightExpression);
                    break;
                case UnaryExpression unary:
                    pending.Push(unary.Expression);
                    break;
                case LogicalExpressionList list:
                    foreach (var item in list) pending.Push(item);
                    break;
            }
        }
    }
}
