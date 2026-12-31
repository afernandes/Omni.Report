using System.Text;
using System.Text.RegularExpressions;
using Reporting.Common;

namespace Reporting.Expressions;

/// <summary>Passes raw placeholder values or explicitly formatted text to a report function.</summary>
internal static partial class ReportFunctionCall
{
    private static readonly BoundedCache<string, string?> Calls = new(256, StringComparer.Ordinal);

    [GeneratedRegex(@"\A\s*(?:Code\.[A-Za-z_][A-Za-z0-9_]*|[Tt][Rr])\s*\(")]
    private static partial Regex CallStart();

    internal static string? WithTypedArguments(string text)
    {
        var trimmed = text.AsSpan().Trim();
        if ((!trimmed.StartsWith("Code.", StringComparison.Ordinal) &&
             !trimmed.StartsWith("Tr", StringComparison.OrdinalIgnoreCase)) || trimmed[^1] != ')' || text.Length > 16_384)
        {
            return null;
        }
        return Calls.GetOrAdd(text, Normalize);
    }

    private static string? Normalize(string text)
    {
        var start = CallStart().Match(text);
        if (!start.Success) return null;

        StringBuilder? result = null;
        int copied = 0, depth = 1;
        for (int i = start.Length; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '\'' or '"':
                    i = TemplateRenderer.FindQuoteEnd(text, i);
                    if (i < 0) return null;
                    break;
                case '[':
                    i = text.IndexOf(']', i + 1);
                    if (i < 0) return null;
                    break;
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    if (depth > 0) break;
                    if (!text.AsSpan(i + 1).IsWhiteSpace()) return null;
                    return result?.Append(text, copied, text.Length - copied).ToString() ?? text;
                case '{':
                    int end = TemplateRenderer.FindClosing(text, i + 1);
                    if (end < 0 || text[i + 1] == '{') return null;
                    var body = text.AsSpan(i + 1, end - i - 1);
                    int colon = TemplateRenderer.FindFormatSeparator(body);
                    result ??= new StringBuilder(text.Length);
                    result.Append(text, copied, i - copied);
                    if (colon < 0)
                    {
                        result.Append('(').Append(body).Append(')');
                    }
                    else
                    {
                        // Format at evaluation time using the current row and report culture.
                        var format = body[(colon + 1)..].ToString()
                            .Replace("\\", "\\\\", StringComparison.Ordinal)
                            .Replace("'", "\\'", StringComparison.Ordinal);
                        result.Append("Format((").Append(body[..colon]).Append("), '").Append(format).Append("')");
                    }
                    copied = end + 1;
                    i = end;
                    break;
            }
        }
        return null;
    }
}
