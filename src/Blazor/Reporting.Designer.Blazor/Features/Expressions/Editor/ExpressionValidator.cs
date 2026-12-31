using System.Text.RegularExpressions;
using NCalc.Extensions;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Checks template syntax and schema references without executing the expression.</summary>
public static class ExpressionValidator
{
    private static readonly Reporting.Expressions.ExpressionFunctionRegistry BuiltIns = new();
    private static readonly Reporting.Expressions.ExpressionCompiler Compiler = new();

    /// <summary>Returns <c>null</c> when the template is valid, otherwise a short
    /// error message ready to render in the property grid / underline tooltip.</summary>
    public static string? Validate(
        string? expression,
        IEnumerable<DesignerDataSource> dataSources,
        IEnumerable<DesignerParameter> parameters) => Validate(expression, dataSources, parameters,
            static (key, arguments) => string.Format(System.Globalization.CultureInfo.CurrentCulture, key, arguments));

    internal static string? Validate(
        string? expression,
        IEnumerable<DesignerDataSource> dataSources,
        IEnumerable<DesignerParameter> parameters,
        Func<string, object?[], string> translate, bool formula = false, string? currentSource = null, Reporting.Expressions.ExpressionFunctionRegistry? functions = null, bool matrixValue = false)
    {
        if (string.IsNullOrEmpty(expression)) return null;

        string? error = null;
        void Check(int start, int length)
        {
            if (error is not null) return;
            var text = expression.Substring(start, length);
            try
            {
                var parsed = Compiler.Compile(text);
                foreach (var name in parsed.GetFunctionNames())
                {
                    if (!name.StartsWith("Code_", StringComparison.Ordinal) &&
                        !Reporting.Expressions.ExpressionFunctionCatalog.IsBuiltIn(name))
                    {
                        error = translate("Unknown function '{0}' at position {1}.", [name, start + 1]);
                        return;
                    }
                }
                if ((functions ?? BuiltIns).Validate(parsed.LogicalExpression!) is { } signature)
                {
                    error = translate("Invalid arguments at position {0}. Expected {1}.", [start + 1, signature]);
                    return;
                }
                error = ValidateReferences(parsed.GetParameterNames().Where(name => !matrixValue || name != "Fields.Value"), dataSources, parameters, translate, currentSource);
            }
            catch (Exception ex) when (ex is Reporting.Expressions.ExpressionParseException or ArgumentException)
            {
                error = text.Length == 0 ? translate("Empty expression at position {0}.", [start + 1])
                    : translate("Invalid expression at position {0}: {1}", [start + 1, text]);
            }
        }

        try
        {
            if (!formula && expression.IndexOfAny(['{', '}']) >= 0)
                Reporting.Expressions.TemplateRenderer.VisitExpressions(expression, Check);
            else if (formula || LooksLikeFormula(expression))
                Check(0, expression.Length);
        }
        catch (Reporting.Expressions.TemplateSyntaxException ex)
        {
            return error ?? translate(ex.Brace == '{' ? "Unmatched opening brace at position {0}."
                : "Unmatched closing brace at position {0}.", [ex.Index + 1]);
        }
        return error;
    }

    internal static bool IsTextTemplate(string text)
    {
        if (text.IndexOfAny(['{', '}']) >= 0 || string.IsNullOrWhiteSpace(text)) return true;
        try { Compiler.Compile(text); return false; }
        catch (Reporting.Expressions.ExpressionParseException) { return true; }
    }

    private static bool LooksLikeFormula(string text)
        => Regex.IsMatch(text, @"^\s*(?:[a-z_][\w.]*\(|[-+]?\d+(?:[.,]\d+)?\s*[+*/<>=-])|\b(?:Fields|Parameters|Variables|Page|ReportItems)\.",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string? ValidateReferences(
        IEnumerable<string> references, IEnumerable<DesignerDataSource> dataSources,
        IEnumerable<DesignerParameter> parameters, Func<string, object?[], string> translate, string? currentSource)
    {
        var sourceList = dataSources.ToList();
        var sourceNames = sourceList.Select(ds => ds.Name).ToHashSet(StringComparer.Ordinal);
        // Multimap: fieldName → list of sources containing it. Used both for membership
        // check (unqualified) and ambiguity detection.
        var fieldOwners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var ds in sourceList)
        {
            foreach (var fieldName in ds.Fields.Select(f => f.Name).Concat(ds.CalculatedFields.Select(f => f.Name)).Distinct(StringComparer.Ordinal))
            {
                if (!fieldOwners.TryGetValue(fieldName, out var list))
                {
                    list = new List<string>(2);
                    fieldOwners[fieldName] = list;
                }
                list.Add(ds.Name);
            }
        }
        var paramNames = parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var reference in references.Where(r => r.StartsWith("Fields.", StringComparison.Ordinal)))
        {
            var path = reference[7..];
            var dot = path.IndexOf('.');
            var head = dot < 0 ? path : path[..dot];
            var tail = dot < 0 ? null : path[(dot + 1)..];

            // Case 1: qualified form Fields.SourceName.Field — head is a source name.
            if (tail is not null && sourceNames.Contains(head))
            {
                var ds = sourceList.First(x => x.Name == head);
                var tailHead = tail.Contains('.') ? tail[..tail.IndexOf('.')] : tail;
                if (ds.Fields.Count > 0 && !ds.Fields.Any(f => f.Name == tailHead) && !ds.CalculatedFields.Any(f => f.Name == tailHead))
                {
                    return translate("Field '{0}' does not exist in source '{1}'. Use {2}.", [tailHead, head, $"{{Fields.{head}.<field>}}"]);
                }
                continue;
            }

            // Case 2: unqualified — must exist in at least one source. If it lives in more
            // than one, flag the ambiguity so the user uses the qualified form.
            if (fieldOwners.TryGetValue(head, out var owners))
            {
                if (owners.Count > 1 && !owners.Contains(currentSource, StringComparer.OrdinalIgnoreCase))
                {
                    return translate("Field '{0}' exists in {1} sources ({2}). Use the qualified name {3}.",
                        [head, owners.Count, string.Join(", ", owners), $"{{Fields.<Source>.{head}}}"]);
                }
                continue;
            }

            // Case 3: nested member access on a single field (e.g. {Fields.Endereco.Rua} when
            // Endereco is itself an object on the row). The dotted head can survive when the
            // full path was registered as a field name.
            if (fieldOwners.ContainsKey(path)) continue;

            if (sourceList.Any(ds => ds.Fields.Count == 0 && (currentSource is null || ds.Name == currentSource))) continue;
            return translate("Unknown field: 'Fields.{0}'.", [path]);
        }

        foreach (var reference in references.Where(r => r.StartsWith("Parameters.", StringComparison.Ordinal)))
        {
            var name = reference[11..];
            if (!paramNames.Contains(name))
            {
                return translate("Unknown parameter: 'Parameters.{0}'.", [name]);
            }
        }
        return null;
    }
}
