using System.Globalization;
using System.Text.RegularExpressions;

namespace Reporting.Parameters;

/// <summary>Checks parameter metadata without invoking a data provider or evaluating an expression.</summary>
public static partial class ParameterDependencies
{
    [GeneratedRegex(@"\A[\p{L}_]\w*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();

    /// <summary>Returns the first structural error, or null for a consistent parameter graph.</summary>
    public static string? Check(IEnumerable<ReportParameter> parameters,
        Func<string, object?[], string>? translate = null,
        IReadOnlyDictionary<string, object?>? overrides = null)
    {
        string Message(string key, params object?[] args) =>
            translate?.Invoke(key, args) ?? string.Format(System.Globalization.CultureInfo.InvariantCulture, key, args);

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var defaults = new List<(string Name, string Dependency)>();
        foreach (var p in parameters)
        {
            if (string.IsNullOrEmpty(p.Name) || !Identifier().IsMatch(p.Name))
                return Message("Invalid parameter name: {0}. Use letters, digits and underscores. Start with a letter or underscore.", p.Name);
            if (!names.Add(p.Name))
                return Message("Duplicate parameter: {0}.", p.Name);

            var dependencies = edges[p.Name] = [];
            if (p.AvailableValues is { } options)
            {
                if (options.IsQuery != !string.IsNullOrWhiteSpace(options.ValueField)
                    || string.IsNullOrWhiteSpace(options.DependsOn) != string.IsNullOrWhiteSpace(options.FilterField)
                    || !options.IsQuery && (!string.IsNullOrWhiteSpace(options.LabelField) || options.IsCascading))
                {
                    return Message("Incomplete value source for parameter {0}.", p.Name);
                }
                foreach (var choice in options.Values)
                {
                    if (!IsValidChoice(choice.Value, p.ValueType))
                        return Message("Invalid choice for parameter {0}. Expected {1}.", p.Name, p.ValueType.Name);
                }
                if (options.IsCascading) dependencies.Add(options.DependsOn!);
            }

            if (p.DefaultValue is not null || overrides?.ContainsKey(p.Name) == true) continue;
            foreach (var dependency in ParameterReferences.Names(p.DefaultValueExpression))
            {
                dependencies.Add(dependency);
                if (!names.Contains(dependency)) defaults.Add((p.Name, dependency));
            }
        }

        var complete = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        string? Visit(string name)
        {
            if (complete.Contains(name)) return null;
            if (!edges.TryGetValue(name, out var dependencies))
                return Message("Parameter {0} references missing parameter {1}.", path[^1], name);
            int start = path.IndexOf(name);
            if (start >= 0)
                return Message("Parameter dependency cycle: {0}.", string.Join(" → ", path.Skip(start).Append(name)));
            path.Add(name);
            foreach (var dependency in dependencies)
            {
                if (Visit(dependency) is { } error) return error;
            }
            path.RemoveAt(path.Count - 1);
            complete.Add(name);
            return null;
        }

        foreach (var name in edges.Keys)
        {
            if (Visit(name) is { } error) return error;
        }
        return defaults.Count == 0 ? null
            : Message("Default for {0} must reference an earlier parameter: {1}.", defaults[0].Name, defaults[0].Dependency);
    }

    private static bool IsValidChoice(string text, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string)) return true;
        if (type == typeof(DateTimeOffset))
            return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        if (type == typeof(DateTime))
        {
            return DateTime.TryParseExact(text, ["yyyy-MM-dd", "O"], CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out _);
        }
        if (type == typeof(decimal))
            return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        if (type == typeof(double))
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number);
        if (type == typeof(float))
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var single) && float.IsFinite(single);
        if (type.IsEnum || Type.GetTypeCode(type) == TypeCode.Object) return true;
        try
        {
            return Convert.ChangeType(text, type, CultureInfo.InvariantCulture) is not null;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            return false;
        }
    }

    /// <summary>Checks a query against a known schema. An opaque host source has no verifiable fields.</summary>
    public static string? CheckFields(ParameterAvailableValues? options, IEnumerable<string> fields,
        Func<string, object?[], string>? translate = null)
    {
        if (options is not { IsQuery: true }) return null;
        var known = fields.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (known.Count == 0) return null;
        foreach (var field in new[] { options.ValueField, options.LabelField, options.FilterField })
        {
            if (string.IsNullOrWhiteSpace(field) || known.Contains(field)) continue;
            const string key = "Field {0} does not exist in data source {1}.";
            return translate?.Invoke(key, [field, options.DataSet]) ?? string.Format(
                System.Globalization.CultureInfo.InvariantCulture, key, field, options.DataSet);
        }
        return null;
    }
}
