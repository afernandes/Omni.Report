using Reporting.Metadata;

namespace Reporting.Expressions;

/// <summary>A dependency failure with the authoring path and the chain leading to it.</summary>
public sealed record LayoutExpressionDiagnostic(string Property, ReportEvaluationPhase Phase, string Code,
    IReadOnlyList<string> Chain)
{
    /// <summary>Formats the same diagnostic for a host or a localized designer.</summary>
    public string Format(Func<string, string>? translate = null)
    {
        if (Code == "InvalidRotation") return Property + ": " + (translate?.Invoke(Chain[0]) ?? Chain[0]);
        var template = Code switch
        {
            "BindingConflict" => "{0} ({1}): conflicting property bindings: {2}.",
            "Cycle" => "{0} ({1}): cyclic dependency: {2}.",
            "InvalidExpression" => "{0} ({1}): invalid expression at {2}.",
            _ => "{0} ({1}): unavailable reference: {2}."
        };
        string phase = Phase.ToString();
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, translate?.Invoke(template) ?? template,
            Property, translate?.Invoke(phase) ?? phase, string.Join(" -> ", Chain));
    }
}
