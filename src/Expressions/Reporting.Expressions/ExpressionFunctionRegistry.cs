using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Reporting.Expressions;

/// <summary>Explicit host-owned functions available through Code.Name in report expressions.</summary>
public sealed class ExpressionFunctionRegistry
{
    private readonly ConcurrentDictionary<string, ApplicationFunction> _functions = new(StringComparer.Ordinal);

    /// <summary>Registered functions in catalog order.</summary>
    public IEnumerable<ApplicationFunction> Functions => _functions.Values.OrderBy(f => f.Category).ThenBy(f => f.Name);

    /// <summary>Publishes a delegate under a unique, case-sensitive expression name.</summary>
    public ExpressionFunctionRegistry Register(string name, Delegate handler, string category = "Application", string description = "")
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (!Regex.IsMatch(name, @"\A[A-Za-z_][A-Za-z0-9_]*\z"))
            throw new ArgumentException("A function name must be a simple identifier.", nameof(name));
        var function = new ApplicationFunction(name, handler, category, description);
        if (!_functions.TryAdd(name, function))
            throw new ArgumentException($"Function 'Code.{name}' is already registered.", nameof(name));
        return this;
    }

    /// <summary>Checks registered call signatures in a parsed formula without invoking any delegate.</summary>
    public string? Validate(NCalc.LogicalExpression node)
    {
        IEnumerable<NCalc.LogicalExpression> children;
        switch (node)
        {
            case NCalc.Function call:
                var name = call.Identifier.Name;
                if (name.Equals("Tr", StringComparison.OrdinalIgnoreCase) && call.Parameters.Count is < 1 or > 65)
                    return "Tr(key, ...)";
                if ((name.Equals("ReportLanguage", StringComparison.OrdinalIgnoreCase) ||
                     name.Equals("ReportCulture", StringComparison.OrdinalIgnoreCase)) && call.Parameters.Count != 0)
                {
                    return $"{name}()";
                }
                if (name.StartsWith("Code_", StringComparison.Ordinal) && _functions.TryGetValue(name[5..], out var function)
                    && call.Parameters.Count != function.ParameterCount)
                {
                    return function.Signature;
                }
                children = call.Parameters;
                break;
            case NCalc.BinaryExpression binary: children = [binary.LeftExpression, binary.RightExpression]; break;
            case NCalc.UnaryExpression unary: children = [unary.Expression]; break;
            case NCalc.TernaryExpression ternary: children = [ternary.LeftExpression, ternary.MiddleExpression, ternary.RightExpression]; break;
            default: return null;
        }
        foreach (var child in children)
            if (Validate(child) is { } problem) return problem;
        return null;
    }

    /// <summary>Routes registered names first and forwards other names to the optional resolver.</summary>
    public Func<string, object?[], object?> CreateResolver(Func<string, object?[], object?>? fallback = null,
        Globalization.ReportMessages? messages = null)
        => (name, args) => _functions.TryGetValue(name, out var function) ? function.Invoke(args, messages)
            : fallback is not null ? fallback(name, args)
            : throw new InvalidOperationException($"Unknown application function 'Code.{name}'.");
}
