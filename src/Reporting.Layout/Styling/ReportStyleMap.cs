using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Layout;

internal sealed class ReportStyleMap(Func<Style, string, string?, Style> visit)
{
    public ReportDefinition Map(ReportDefinition report)
    {
        var detail = report.Detail;
        return report with
        {
            NamedStyles = new(report.NamedStyles.ToDictionary(pair => pair.Key,
                pair => visit(pair.Value, pair.Key, null), StringComparer.Ordinal)),
            ReportHeader = Band(report.ReportHeader, "ReportHeader"),
            PageHeader = Band(report.PageHeader, "PageHeader"),
            Groups = new(report.Groups.Select(group => group with
            {
                Header = Band(group.Header, $"{group.Name}.Header"),
                Footer = Band(group.Footer, $"{group.Name}.Footer")
            })),
            Detail = detail with
            {
                Elements = Elements(detail.Elements, "Detail"),
                ConditionalFormats = Rules(detail.ConditionalFormats, "Detail"),
                SubDetails = new(detail.SubDetails.Select((sub, index) =>
                {
                    var path = $"SubDetail[{index + 1}]";
                    return sub with
                    {
                        Header = Band(sub.Header, $"{path}.Header"),
                        Footer = Band(sub.Footer, $"{path}.Footer"),
                        Elements = Elements(sub.Elements, path),
                        ConditionalFormats = Rules(sub.ConditionalFormats, path)
                    };
                }))
            },
            PageFooter = Band(report.PageFooter, "PageFooter"),
            ReportFooter = Band(report.ReportFooter, "ReportFooter")
        };
    }

    private ReportBand? Band(ReportBand? band, string path) => band is null ? null : band with
    {
        Elements = Elements(band.Elements, path),
        ConditionalFormats = Rules(band.ConditionalFormats, path)
    };

    private EquatableArray<ConditionalFormat> Rules(EquatableArray<ConditionalFormat> rules, string path, string? id = null)
        => new(rules.Select((rule, index) => rule with { Style = visit(rule.Style, $"{path}.Rules[{index + 1}]", id) }));

    private EquatableArray<TextRun> Runs(EquatableArray<TextRun> runs, string path, string id)
        => new(runs.Select((run, index) => run.Style is null ? run :
            run with { Style = visit(run.Style, $"{path}.Runs[{index + 1}]", id) }));

    private EquatableArray<ReportElement> Elements(EquatableArray<ReportElement> items, string path)
        => new(items.Select((item, index) => Element(item, $"{path}.{item.Name ?? $"{item.GetType().Name}[{index + 1}]"}", item.Id)));

    private ReportElement Element(ReportElement item, string path, string id)
    {
        item = item with
        {
            Style = visit(item.Style, path, id),
            ConditionalFormats = Rules(item.ConditionalFormats, path, id)
        };
        return item switch
        {
            RectangleElement box => box with { Children = Elements(box.Children, path) },
            TablixElement table => table with
            {
                Cells = new(table.Cells.Select((cell, index) => cell.Content is null ? cell :
                    cell with { Content = Element(cell.Content, $"{path}.Cells[{index + 1}]", id) }))
            },
            TextBoxElement text => text with
            {
                TextRuns = Runs(text.TextRuns, path, id),
                Paragraphs = new(text.Paragraphs.Select((paragraph, index) => paragraph with
                {
                    Runs = Runs(paragraph.Runs, $"{path}.Paragraphs[{index + 1}]", id)
                }))
            },
            _ => item
        };
    }
}
