using System.Text.RegularExpressions;
using Reporting.Layout.Internal;

namespace Reporting.Layout.Analysis;

/// <summary>Collects potential field references across the report for manual schema review.
/// A match is advisory because different data regions may share field names.</summary>
public static partial class FieldReferenceReview
{
    [GeneratedRegex(@"\bFields[.!]([\w.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reference();

    /// <summary>Finds referenced field names without executing expressions or scripts.</summary>
    public static IReadOnlySet<string> Collect(ReportDefinition report)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in DefinitionInspection.Walk(report).OfType<string>())
        {
            foreach (Match match in Reference().Matches(text)) result.Add(match.Groups[1].Value);
        }
        return result;
    }
}
