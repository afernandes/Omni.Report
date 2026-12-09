using Reporting.Elements;
using Reporting.Expressions;

namespace Reporting.Layout.Internal;

/// <summary>Stores a target only when every source row in an intersection agrees on its parameters.</summary>
internal sealed class MatrixDrillthroughIndex(ElementAction action)
{
    private readonly Dictionary<(string[] Row, string[] Column), ReportDrillthrough?> _targets = [];

    internal ReportDrillthrough? Get(string[] row, string[] column) => _targets.GetValueOrDefault((row, column));

    internal void Include(string[] row, string[] column, ExpressionEvaluator evaluator, IReportExpressionContext context)
    {
        var key = (row, column);
        bool known = _targets.TryGetValue(key, out var existing);
        if (known && existing is null) return;

        var parameters = known ? null : new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var mapping in action.DrillthroughParameters)
        {
            if (mapping.Omit) continue;
            object? value;
            try
            {
                value = evaluator.Evaluate(mapping.Value.TrimStart('='), context);
            }
            catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException)
            {
                value = null;
            }
            if (value is null || !PreparedScalarConverter.Supports(value) || parameters?.TryAdd(mapping.Name, value) == false ||
                existing is not null && !Equals(existing.Parameters[mapping.Name], value))
            {
                _targets[key] = null;
                return;
            }
        }
        if (parameters is not null)
        {
            _targets.Add(key, new ReportDrillthrough(action.DrillthroughReportName!, parameters));
        }
    }
}
