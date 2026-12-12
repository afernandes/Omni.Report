using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Authoring;

/// <summary>Generates a regular, editable report without a dependency on the Designer.</summary>
public sealed record ReportBlueprint(
    string Name, ReportTemplate Template, PageSetup Page, string? Source = null,
    IReadOnlyList<string>? Fields = null, string? Group = null, string? Column = null,
    string? Total = null, string? Filter = null, string? Sort = null, bool Descending = false,
    string? Relation = null, Color? Accent = null, bool Count = false)
{
    private static Unit Mm(double value) => Unit.FromMm(value);
    private Style Heading => new(Font: new Font("Arial", 10, FontStyle.Bold),
        ForeColor: Color.White, BackgroundColor: Accent ?? Color.FromRgb(34, 78, 121));
    private static string Field(string name) => $"Fields.{name}";
    private static string Token(string name) => $"{{{Field(name)}}}";

    /// <summary>Builds the report against a schema, without reading data or inheriting document scripts.</summary>
    public ReportDefinition Build(IEnumerable<DataSourceDefinition> schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Name);
        var page = Template == ReportTemplate.Thermal
            ? new PageSetup(PaperSize.Thermal80, Margins: Thickness.Uniform(Mm(3))) : Page;
        var width = page.GetColumnWidth();
        if (width.Mils <= 0 || page.Columns < 1 || (!page.IsContinuous && page.ContentHeight.Mils <= 0))
        {
            throw new ArgumentException("Review margins and columns.");
        }
        var sources = schema.ToArray();
        var report = ReportDefinition.Empty(Name.Trim()) with { PageSetup = page, DataSources = new(sources) };
        if (Template == ReportTemplate.Blank) return report with { Detail = DetailBand.Empty with { Height = Mm(30) } };

        var source = sources.FirstOrDefault(d => d.Name == Source) ?? throw new ArgumentException("Select a data source.");
        var fields = Fields?.Distinct().ToArray() ?? [];
        var names = source.Fields.Select(f => f.Name).Concat(source.CalculatedFields.Select(f => f.Name)).ToHashSet();
        if (fields.Length == 0 || fields.Any(f => !names.Contains(f)) ||
            new[] { Group, Column, Total, Sort }.Any(f => f is not null && !names.Contains(f)))
        {
            throw new ArgumentException("Choose valid fields.");
        }
        if ((Template is ReportTemplate.Grouped or ReportTemplate.Matrix && Group is null) ||
            (Template == ReportTemplate.Matrix && (Column is null || Column == Group)) ||
            (Template is ReportTemplate.Invoice or ReportTemplate.Matrix && Total is null))
        {
            throw new ArgumentException("Choose the required groups and measure.");
        }
        var sorts = new List<SortDescriptor>();
        if (Template == ReportTemplate.Grouped) sorts.Add(new(Field(Group!)));
        if (Sort is not null && (Template != ReportTemplate.Grouped || Sort != Group))
        {
            sorts.Add(new(Field(Sort), Descending ? SortDirection.Descending : SortDirection.Ascending));
        }
        var filter = string.IsNullOrWhiteSpace(Filter) ? null : Filter.Trim();
        var detail = new DetailBand(Mm(7), [], DataSetName: Source, FilterExpression: filter, SortExpressions: new(sorts));
        var amount = Total is null ? "" : Count ? $"Count({Field(Total)})" : $"Sum({Field(Total)})";
        if (Template == ReportTemplate.Matrix)
        {
            var matrix = new TablixElement
            {
                Bounds = new(Unit.Zero, Unit.Zero, width, Mm(24)),
                DataSetName = Source,
                RowGroups = new([new("Rows", Field(Group!))]),
                ColumnGroups = new([new("Columns", Field(Column!))]),
                Cells = new([new(0, 0, new LabelElement { Text = Group!, Style = Heading }),
                         new(1, 1, new TextBoxElement { Expression = amount })]),
                RowSubtotals = true,
                ColumnSubtotals = true
            };
            return report with
            {
                DataSources = new(sources.Select(d => d == source ? d with
                {
                    FilterExpression = filter ?? d.FilterExpression,
                    SortExpressions = sorts.Count > 0 ? new(sorts) : d.SortExpressions
                } : d)),
                Detail = new DetailBand(Mm(24), new([matrix]), CanGrow: true)
            };
        }
        if (Template == ReportTemplate.Labels)
        {
            var labels = page.Labels ?? throw new ArgumentException("Configure label height and spacing.");
            if (labels.Height < Mm(fields.Length * 5) || labels.Height > page.ContentHeight || labels.RowSpacing < Unit.Zero)
            {
                throw new ArgumentException("Adjust label height or select fewer fields.");
            }
            return report with { Detail = detail with
            {
                Height = labels.Height,
                Elements = new(fields.Select((f, index) => (ReportElement)new TextBoxElement
                {
                    Bounds = new(Unit.Zero, Mm(index * 5), width, Mm(5)), Expression = Token(f),
                    Style = index == 0 ? Heading : Style.Default
                }))
            } };
        }

        var stacked = Template == ReportTemplate.Thermal;
        var rowHeight = stacked ? Mm(fields.Length * 6) : Mm(7);
        detail = detail with { Height = rowHeight, Elements = Row(fields, width, false, stacked), CanGrow = true };
        if (Template == ReportTemplate.MasterDetail)
        {
            var link = source.Relations.FirstOrDefault(r => r.Name == Relation);
            var child = sources.FirstOrDefault(s => s.Name == link?.ChildSource);
            if (link is null || child is null || child.Fields.Count == 0) throw new ArgumentException("Choose a child relation.");
            var columns = child.Fields.Select(f => f.Name).ToArray();
            detail = detail with { SubDetails = new([new("Items", link.Name, Mm(7), Row(columns, width, false),
                Header: new(BandKind.GroupHeader, Mm(7), Row(columns, width, true)))]) };
        }
        report = report with { Detail = detail };
        if (!stacked)
        {
            report = report with { PageHeader = new(BandKind.PageHeader, Mm(7), Row(fields, width, true)) };
        }
        if (Template is ReportTemplate.Invoice or ReportTemplate.Thermal)
        {
            report = report with { ReportHeader = new(BandKind.ReportHeader, Mm(12),
                new([new LabelElement { Text = Name, Style = Heading, Bounds = new(Unit.Zero, Unit.Zero, width, Mm(10)) }])) };
        }
        if (Template == ReportTemplate.Grouped)
        {
            var header = new ReportBand(BandKind.GroupHeader, Mm(8),
                new([new TextBoxElement { Expression = Token(Group!), Style = Heading, Bounds = new(Unit.Zero, Unit.Zero, width, Mm(7)) }]));
            report = report with { Groups = new([new("Group", Field(Group!), header,
                Total is null ? null : Summary(BandKind.GroupFooter, amount.Replace(")", ", 'Group')", StringComparison.Ordinal), width))]) };
        }
        return Total is null ? report : report with { ReportFooter = Summary(BandKind.ReportFooter, amount, width) };
    }

    private ReportBand Summary(BandKind kind, string expression, Unit width) => new(kind, Mm(9),
        new([new TextBoxElement
        {
            Expression = Count ? $"Total: {{{expression}}}" : $"Total: {{{expression}:{(Template == ReportTemplate.Invoice ? "C" : "N2")}}}",
            Bounds = new(Unit.Zero, Unit.Zero, width, Mm(8)), Style = Heading with { HorizontalAlignment = HorizontalAlignment.Right }
        }]));

    private EquatableArray<ReportElement> Row(string[] fields, Unit width, bool header, bool stacked = false)
    {
        var cells = new List<ReportElement>();
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            var x = stacked ? 0 : width.Mils * i / fields.Length;
            var right = stacked ? width.Mils : width.Mils * (i + 1) / fields.Length;
            var box = new Rectangle(new Unit(x), stacked ? Mm(i * 6) : Unit.Zero, new Unit(right - x), Mm(6));
            cells.Add(header ? new LabelElement { Bounds = box, Text = field, Style = Heading }
                : new TextBoxElement { Bounds = box, Expression = (stacked ? field + ": " : "") + Token(field), CanGrow = true });
        }
        return new(cells);
    }
}
