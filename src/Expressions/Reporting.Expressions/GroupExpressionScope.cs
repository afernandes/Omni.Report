namespace Reporting.Expressions;

internal sealed class GroupExpressionScope(string name, object? key)
{
    internal string Name { get; } = name;
    internal object? Key { get; } = key;
    internal DictionaryLookup Variables { get; } = new();
    internal List<DictionaryLookup> Rows { get; } = [];
    internal int SequentialRows { get; private set; }
    private Dictionary<(string Field, bool CountOnly), FieldAggregateAccumulator>? _totals;

    internal void Accumulate(HashSet<(string Field, bool CountOnly)> fields, DictionaryLookup row)
    {
        SequentialRows++;
        foreach (var key in fields)
        {
            _totals ??= [];
            if (!_totals.TryGetValue(key, out var total))
            {
                _totals[key] = total = new FieldAggregateAccumulator();
            }
            total.AppendValue(row[key.Field], key.CountOnly);
        }
    }

    internal object Total(string function, string field)
    {
        var key = (field, function.Equals("Count", StringComparison.OrdinalIgnoreCase));
        if (_totals is null || !_totals.TryGetValue(key, out var total))
        {
            throw new InvalidOperationException("The requested field was not included in the sequential group plan.");
        }
        return total.Value(function);
    }
}
