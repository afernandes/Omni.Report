using System.Text.RegularExpressions;

namespace Reporting.Serialization.Internal;

internal static partial class RdlMatrixExpression
{
    // Match string literals first so a field name or function written inside a label stays literal.
    [GeneratedRegex("""'(?:(?:'')|[^'])*'|"(?:(?:"")|[^"])*"|\bFields\.(?<source>[A-Za-z_]\w*)\.(?<field>[A-Za-z_]\w*)|\b(?<aggregate>Sum|Count|CountRows|Avg|Average|Min|Max|First|Last|CountDistinct|VarP?|StDevP?|RunningValue|RunningTotal)\s*(?=\()""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tokens();

    public static string Project(string expression, string? dataset)
    {
        if (string.IsNullOrWhiteSpace(expression)) return expression;
        bool aggregate = false;
        var body = Tokens().Replace(expression, match =>
        {
            aggregate |= match.Groups["aggregate"].Success;
            return match.Groups["source"].Success && string.Equals(match.Groups["source"].Value, dataset, StringComparison.OrdinalIgnoreCase)
                ? "Fields." + match.Groups["field"].Value : match.Value;
        });
        return aggregate ? body : $"Sum({body})";
    }
}
