using Reporting.Bands;
using Reporting.Elements;

namespace Reporting.Serialization.Internal;

internal static class RdlStyleDiagnostics
{
    internal static void Check(ReportDefinition report, List<string> warnings)
    {
        if (report.NamedStyles.Count > 0)
        {
            warnings.Add("RDL_NAMED_STYLES: Named styles and their inheritance are not exported to RDL.");
        }
        if (report.Detail.SubDetails.Any(sub => sub.Elements.Any(HasRotation))
            || Bands(report).Any(band => band is not null && band.Elements.Any(HasRotation)))
        {
            warnings.Add("RDL_TEXT_ANGLE: RDL cannot preserve upside-down text or angle expressions.");
        }
        if (report.Detail.SubDetails.Any(sub => sub.ConditionalFormats.Count > 0 || sub.Elements.Any(HasRules))
            || Bands(report).Any(band => band is not null &&
            (band.ConditionalFormats.Count > 0 || band.Elements.Any(HasRules))))
        {
            warnings.Add("RDL_STYLE_RULES: Conditional rules are not translated into SSRS property expressions.");
        }
    }

    private static bool HasRotation(ReportElement element) => element switch
    {
        TextElement text => text.Angle is not (0 or 90 or 270) || text.PropertyExpressions.ContainsKey(nameof(TextElement.Angle)),
        RectangleElement box => box.Children.Any(HasRotation),
        TablixElement table => table.Cells.Any(cell => cell.Content is { } content && HasRotation(content)),
        _ => false
    };

    private static bool HasRules(ReportElement element) =>
        element.ConditionalFormats.Count > 0 || element switch
        {
            RectangleElement box => box.Children.Any(HasRules),
            TablixElement table => table.Cells.Any(cell => cell.Content is { } content && HasRules(content)),
            _ => false
        };

    private static IEnumerable<IBand?> Bands(ReportDefinition report)
    {
        yield return report.ReportHeader;
        yield return report.PageHeader;
        yield return report.Detail;
        foreach (var group in report.Groups)
        {
            yield return group.Header;
            yield return group.Footer;
        }
        foreach (var sub in report.Detail.SubDetails)
        {
            yield return sub.Header;
            yield return sub.Footer;
        }
        yield return report.PageFooter;
        yield return report.ReportFooter;
    }
}
