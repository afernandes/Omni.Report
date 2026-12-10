using System.Globalization;
using System.Text;

namespace Reporting.Expressions;

/// <summary>
/// Renders interpolation templates of the form <c>"Total: {Fields.Total:C} (página {PageNumber})"</c>.
/// Each <c>{ ... }</c> contains an expression and an optional <c>:format</c> spec, separated by a colon.
/// Literal braces are escaped as <c>{{</c> and <c>}}</c>.
/// </summary>
public sealed class TemplateRenderer
{
    private readonly ExpressionEvaluator _evaluator;

    /// <summary>Creates a renderer.</summary>
    /// <param name="evaluator">Evaluator used for the embedded expressions. Passing the report's own keeps
    /// the shared parse cache; null builds a private one.</param>
    public TemplateRenderer(ExpressionEvaluator? evaluator = null)
        => _evaluator = evaluator ?? new ExpressionEvaluator();

    /// <summary>Renders the template against <paramref name="context"/>.</summary>
    public string Render(string template, IReportExpressionContext context)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);

        var sb = new StringBuilder(template.Length);
        Walk(template, sb, (start, length, format) =>
        {
            var value = _evaluator.Evaluate(template.Substring(start, length), context);
            sb.Append(ValueFormatter.Format(value, format, context.Culture));
        });
        return sb.ToString();
    }

    /// <summary>Visits each expression in the same order and at the same offsets as Render, without evaluating it.</summary>
    public static void VisitExpressions(string template, Action<int, int> visit)
        => Walk(template, null, (start, length, _) => visit(start, length));

    private static void Walk(string template, StringBuilder? output, Action<int, int, string?> visit)
    {
        for (int i = 0; i < template.Length; i++)
        {
            char c = template[i];
            if (c is '{' or '}')
            {
                if (i + 1 < template.Length && template[i + 1] == c)
                {
                    output?.Append(c);
                    i++;
                    continue;
                }
                if (c == '}') throw new TemplateSyntaxException(c, i);
                int end = FindClosing(template, i + 1);
                if (end < 0) throw new TemplateSyntaxException(c, i);
                var body = template.AsSpan(i + 1, end - i - 1);
                int colon = FindFormatSeparator(body);
                visit(i + 1, colon < 0 ? body.Length : colon, colon < 0 ? null : body[(colon + 1)..].ToString());
                i = end;
                continue;
            }
            output?.Append(c);
        }
    }

    /// <summary>If the template is a SINGLE placeholder spanning the whole (trimmed) string with no inline
    /// <c>:format</c> — e.g. <c>"{Fields.preco}"</c> — returns true and yields the inner expression. This
    /// lets a caller evaluate it to a typed value and apply the ELEMENT's own Format property (SSRS-style:
    /// a textbox bound to a single value is formatted by its Format property). Returns false for mixed
    /// templates, multiple placeholders, or a placeholder that already carries an inline format (which wins).</summary>
    public static bool TryGetSingleExpression(string template, out string expression)
    {
        ArgumentNullException.ThrowIfNull(template);
        expression = string.Empty;
        var trimmed = template.Trim();
        if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[1] == '{' || trimmed[^1] != '}')
        {
            return false;
        }
        var end = FindClosing(trimmed, 1);
        if (end != trimmed.Length - 1) // the lone placeholder must close exactly at the end
        {
            return false;
        }
        var body = trimmed.AsSpan(1, end - 1);
        if (FindFormatSeparator(body) >= 0) // an inline :format is present → it takes precedence
        {
            return false;
        }
        expression = body.Trim().ToString();
        return expression.Length > 0;
    }

    /// <summary>Extracts a single placeholder and its optional format without evaluating it.</summary>
    public static bool TryGetSingleValue(string template, out string expression, out string? format)
    {
        expression = string.Empty;
        format = null;
        var trimmed = template.Trim();
        if (trimmed.Length < 3 || trimmed[0] != '{' || trimmed[1] == '{' || FindClosing(trimmed, 1) != trimmed.Length - 1) return false;
        var body = trimmed.AsSpan(1, trimmed.Length - 2);
        int colon = FindFormatSeparator(body);
        expression = (colon < 0 ? body : body[..colon]).Trim().ToString();
        if (colon >= 0) format = body[(colon + 1)..].ToString();
        return expression.Length > 0;
    }

    /// <summary>Returns <c>true</c> if the input contains at least one placeholder.</summary>
    public static bool HasPlaceholders(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        for (int i = 0; i < template.Length - 1; i++)
        {
            if (template[i] == '{' && template[i + 1] != '{')
            {
                return true;
            }
        }
        return false;
    }

    private static int FindClosing(string template, int start)
    {
        int depth = 1;
        for (int i = start; i < template.Length; i++)
        {
            char c = template[i];
            if (c == '\'' || c == '"')
            {
                // skip string literals inside the expression
                int end = FindQuoteEnd(template.AsSpan(), i);
                if (end < 0)
                {
                    return -1;
                }
                i = end;
                continue;
            }
            if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }
        return -1;
    }

    private static int FindQuoteEnd(ReadOnlySpan<char> text, int start)
    {
        for (int i = start + 1; i < text.Length; i++)
        {
            if (text[i] == '\\') i++;
            else if (text[i] == text[start]) return i;
        }
        return -1;
    }

    private static int FindFormatSeparator(ReadOnlySpan<char> body)
    {
        int depth = 0;
        int ternaries = 0;
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (c == '(' || c == '[')
            {
                depth++;
            }
            else if (c == ')' || c == ']')
            {
                depth--;
            }
            else if (c == '\'' || c == '"')
            {
                int end = FindQuoteEnd(body, i);
                if (end < 0)
                {
                    return -1;
                }
                i = end;
            }
            else if (c == '?' && depth == 0)
            {
                ternaries++;
            }
            else if (c == ':' && depth == 0 && ternaries > 0)
            {
                ternaries--;
            }
            else if (c == ':' && depth == 0)
            {
                return i;
            }
        }
        return -1;
    }
}
