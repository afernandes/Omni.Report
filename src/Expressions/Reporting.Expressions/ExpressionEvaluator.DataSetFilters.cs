using System.Collections;
using System.Globalization;
using NCalc;

namespace Reporting.Expressions;

public sealed partial class ExpressionEvaluator
{
    // Keep predicates as parsed nodes so literals and nested arguments survive splitting.
    internal IEnumerable<(Func<object?> Value, Func<object?>? Limit)> DataSetFilters(
        string expression, ReportExpressionContext context)
    {
        Func<object?> BindNode(LogicalExpression node) => () =>
            EvaluateBound(ExpressionCompiler.FromNode(node), expression, context, context.CancellationToken);

        var compiled = _compiler.Compile(expression);
        if (!expression.Contains("TopN", StringComparison.OrdinalIgnoreCase)
            || !compiled.GetFunctionNames().Contains("TopN", StringComparer.OrdinalIgnoreCase))
        {
            yield return (BindNode(compiled.LogicalExpression!), null);
            yield break;
        }

        var pending = new Stack<LogicalExpression>();
        pending.Push(compiled.LogicalExpression!);
        while (pending.TryPop(out var node))
        {
            if (node is BinaryExpression { Type: BinaryExpressionType.And } and)
            {
                pending.Push(and.RightExpression);
                pending.Push(and.LeftExpression);
            }
            else if (node is Function call && call.Identifier.Name.Equals("TopN", StringComparison.OrdinalIgnoreCase)
                && call.Parameters.Count == 2)
            {
                yield return (BindNode(call.Parameters[0]), BindNode(call.Parameters[1]));
            }
            else
            {
                yield return (BindNode(node), null);
            }
        }
    }

    private static bool MatchesFilterValue(object? value, object? candidate, CultureInfo culture)
    {
        if (candidate is IEnumerable values and not string)
        {
            foreach (var item in values)
                if (CompareFilterValues(value, item, culture) == 0) return true;
            return false;
        }
        return CompareFilterValues(value, candidate, culture) == 0;
    }

    internal static int CompareFilterValues(object? left, object? right, CultureInfo culture)
    {
        if (left is null or DBNull) return right is null or DBNull ? 0 : -1;
        if (right is null or DBNull) return 1;
        if (left is string text)
            return culture.CompareInfo.Compare(text, Convert.ToString(right, CultureInfo.InvariantCulture));
        if (left is IComparable comparable && left.GetType() == right.GetType())
            return comparable.CompareTo(right);
        if (left is DateTime || right is DateTime)
            return Convert.ToDateTime(left, culture).CompareTo(Convert.ToDateTime(right, culture));
        if (left is bool || right is bool)
            return Convert.ToBoolean(left, culture).CompareTo(Convert.ToBoolean(right, culture));
        return Convert.ToDecimal(left, CultureInfo.InvariantCulture)
            .CompareTo(Convert.ToDecimal(right, CultureInfo.InvariantCulture));
    }
}
