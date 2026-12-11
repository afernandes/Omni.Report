using System.Text.RegularExpressions;

namespace Reporting.Parameters;

/// <summary>Reads explicit parameter tokens in formulas, skipping quoted strings and partial names.</summary>
public static partial class ParameterReferences
{
    [GeneratedRegex("""'(?:''|\\.|[^'\\])*'|"(?:""|\\.|[^"\\])*"|(?<![\w.])Parameters\.(?<name>[\p{L}_][\w]*)""", RegexOptions.CultureInvariant)]
    private static partial Regex Tokens();

    /// <summary>Returns the parameter names in a formula, in occurrence order.</summary>
    public static IEnumerable<string> Names(string? formula)
    {
        if (string.IsNullOrEmpty(formula)) yield break;
        foreach (Match match in Tokens().Matches(formula))
        {
            if (match.Groups["name"].Success)
                yield return match.Groups["name"].Value;
        }
    }

    /// <summary>Renames a qualified reference without replacing literals or longer identifiers.</summary>
    public static string Rename(string formula, string before, string after) =>
        Tokens().Replace(formula, match => match.Groups["name"].Success && match.Groups["name"].Value == before
            ? $"Parameters.{after}" : match.Value);
}
