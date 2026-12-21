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
        bool AnyRotation(bool graphics) =>
            report.Detail.SubDetails.Any(sub => sub.Elements.Any(e => HasRotation(e, graphics))) ||
            Bands(report).Any(band => band is not null && band.Elements.Any(e => HasRotation(e, graphics)));
        if (AnyRotation(false))
        {
            warnings.Add("RDL_TEXT_ANGLE: RDL supports only fixed text angles of 0, 90 or 270 degrees.");
        }
        if (AnyRotation(true))
        {
            warnings.Add("RDL_GRAPHIC_ANGLE: Image, barcode and container rotation cannot be exported to RDL.");
        }
        if (report.Detail.SubDetails.Any(sub => sub.ConditionalFormats.Count > 0 || sub.Elements.Any(HasRules))
            || Bands(report).Any(band => band is not null &&
            (band.ConditionalFormats.Count > 0 || band.Elements.Any(HasRules))))
        {
            warnings.Add("RDL_STYLE_RULES: Conditional rules are not translated into SSRS property expressions.");
        }
    }

    private static bool HasRotation(ReportElement element, bool graphics) => element switch
    {
        TextElement text => !graphics && (text.Angle is not (0 or 90 or 270) || text.PropertyExpressions.ContainsKey(nameof(TextElement.Angle))),
        RectangleElement box when box.Children.Any(child => HasRotation(child, graphics)) => true,
        IRotationTarget symbol => graphics && (symbol.Angle != 0 || element.PropertyExpressions.ContainsKey(nameof(RotatableElement.Angle))),
        TablixElement table => table.Cells.Any(cell => cell.Content is { } content && HasRotation(content, graphics)),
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
