using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Paper;

namespace Reporting.Layout;

/// <summary>Shares one traversal between discovery and execution. Never evaluates a binding.</summary>
internal sealed class ContentProjection(Func<ReportMessage, string> resolve)
{
    internal ReportDefinition Project(ReportDefinition source)
    {
        var detail = source.Detail;
        return source with
        {
            PageSetup = source.PageSetup with
            {
                Watermark = Watermark(source.PageSetup.Watermark, "Page.Watermark.Text")
            },
            Watermarks = source.Watermarks is not { } policy ? null : policy with
            {
                Marks = EquatableArray.From(policy.Marks.Select(mark =>
                    !string.IsNullOrWhiteSpace(mark.TextExpression) ? mark : mark with
                    {
                        Appearance = Watermark(mark.Appearance, $"Watermarks.{mark.Name}.Text")!
                    }))
            },
            Parameters = EquatableArray.From(source.Parameters.Select(parameter =>
                ParameterContent.Project(parameter, resolve))),
            ReportHeader = Band(source.ReportHeader),
            PageHeader = Band(source.PageHeader),
            PageFooter = Band(source.PageFooter),
            ReportFooter = Band(source.ReportFooter),
            Groups = EquatableArray.From(source.Groups.Select(group =>
                group with { Header = Band(group.Header), Footer = Band(group.Footer) })),
            Detail = detail with
            {
                Elements = Items(detail.Elements),
                NoRowsMessage = Optional("Detail.NoRowsMessage", detail.NoRowsMessage),
                SubDetails = EquatableArray.From(detail.SubDetails.Select(child => child with
                {
                    Header = Band(child.Header),
                    Footer = Band(child.Footer),
                    Elements = Items(child.Elements),
                    NoRowsMessage = child.NoRowsMessage is null ? null :
                        Template($"SubDetails.{child.Name}.NoRowsMessage", child.NoRowsMessage)
                }))
            }
        };
    }

    private PageWatermark? Watermark(PageWatermark? mark, string key) =>
        mark?.Text is not { } text ? mark : mark with { Text = text with { Value = Literal(key, text.Value) } };

    private ReportBand? Band(ReportBand? band) => band is null ? null : band with { Elements = Items(band.Elements) };

    private EquatableArray<ReportElement> Items(EquatableArray<ReportElement> elements) =>
        EquatableArray.From(elements.Select(Element));

    internal ReportElement Element(ReportElement element)
    {
        var id = element.Id;
        var result = element switch
        {
            LabelElement label => label with { Text = Literal($"{id}.Text", label.Text) },
            TextBoxElement box when box.TextRuns.Count > 0 || box.Paragraphs.Count > 0 => box with
            {
                TextRuns = Runs(id, box.TextRuns),
                Paragraphs = EquatableArray.From(box.Paragraphs.Select((paragraph, index) => paragraph with
                {
                    Runs = Runs($"{id}.Paragraphs.{index}", paragraph.Runs)
                }))
            },
            TextBoxElement box when !box.PropertyExpressions.ContainsKey(nameof(TextBoxElement.Expression)) =>
                box with { Expression = Template($"{id}.Expression", box.Expression) },
            TablixElement table => Table(table),
            ChartElement chart => chart with
            {
                Title = Optional($"{id}.Title", chart.Title),
                CategoryAxisTitle = Optional($"{id}.CategoryAxisTitle", chart.CategoryAxisTitle),
                ValueAxisTitle = Optional($"{id}.ValueAxisTitle", chart.ValueAxisTitle),
                Series = EquatableArray.From(chart.Series.Select((series, index) =>
                    series with { Name = Literal($"{id}.Series.{index}.Name", series.Name) }))
            },
            GaugeElement gauge => gauge with { Title = Optional($"{id}.Title", gauge.Title) },
            IndicatorElement indicator => indicator with { Title = Optional($"{id}.Title", indicator.Title) },
            RectangleElement rectangle => rectangle with { Children = Items(rectangle.Children) },
            Reporting.Components.ILocalizableReportComponent component =>
                component.Localize((path, text) => Literal($"{id}.{path}", text)),
            _ => element
        };
        return string.IsNullOrWhiteSpace(element.DocumentMapLabel) ? result : result with
        {
            DocumentMapLabel = resolve(new($"{id}.DocumentMapLabel", element.DocumentMapLabel, IsTemplate: true))
        };
    }

    private EquatableArray<TextRun> Runs(string prefix, EquatableArray<TextRun> runs) =>
        EquatableArray.From(runs.Select((run, index) =>
        {
            string key = $"{prefix}.Runs.{index}.Value";
            return run.Kind switch
            {
                TextRunKind.Literal when !string.IsNullOrWhiteSpace(run.Value) =>
                    run with { Value = Literal(key, run.Value) },
                TextRunKind.Template => run with { Value = Template(key, run.Value) },
                _ => run
            };
        }));

    private TablixElement Table(TablixElement table)
    {
        bool totals = table.IsMatrix() && (table.RowSubtotals || table.ColumnSubtotals);
        return table with
        {
            Cells = EquatableArray.From(table.Cells.Select(cell => cell with
            {
                Content = cell.Content is null ? null : Element(cell.Content),
                MeasureTitle = Optional($"{table.Id}.Measures.{cell.Content?.Id ?? $"{cell.RowIndex}.{cell.ColumnIndex}"}.Title",
                    cell.MeasureTitle)
            })),
            SubtotalLabel = totals || table.SubtotalLabel is not null
                ? resolve(new($"{table.Id}.SubtotalLabel", table.SubtotalLabel ?? "Total {0}", IsComponentPattern: true)) : null,
            GrandTotalLabel = totals || table.GrandTotalLabel is not null
                ? Literal($"{table.Id}.GrandTotalLabel", table.GrandTotalLabel ?? "Total geral") : null,
            NoRowsMessage = Optional($"{table.Id}.NoRowsMessage", table.NoRowsMessage)
        };
    }

    private string Literal(string key, string original) => resolve(new(key, original));

    private string? Optional(string key, string? original) =>
        string.IsNullOrWhiteSpace(original) ? original : Literal(key, original);

    private string Template(string key, string original) => ReportMessage.IsTranslatable(original)
        ? resolve(new(key, original, IsTemplate: true)) : original;
}
