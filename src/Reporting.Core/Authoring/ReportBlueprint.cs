using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Authoring;

/// <summary>Generates a regular, editable report without a dependency on the Designer.</summary>
public sealed partial record ReportBlueprint(
    string Name, ReportTemplate Template, PageSetup Page, string? Source = null,
    IReadOnlyList<string>? Fields = null, string? Group = null, string? Column = null,
    string? Total = null, string? Filter = null, string? Sort = null, bool Descending = false,
    string? Relation = null, Color? Accent = null, bool Count = false, bool ConfirmNumeric = false)
{
    private static Unit Mm(double value) => Unit.FromMm(value);
    private Style Heading => new(Font: new Font("Arial", 10, FontStyle.Bold),
        ForeColor: Color.White, BackgroundColor: Accent ?? Color.FromRgb(34, 78, 121));
    private static string Field(string name) => $"Fields.{name}";
    private static string Token(string name) => $"{{{Field(name)}}}";

    /// <summary>Uses the same schema and declared parameters as the Designer without inheriting report scripts.</summary>
    public ReportDefinition BuildFrom(ReportDefinition schema) => Template == ReportTemplate.Blank
        ? Build([]) : Build(schema.DataSources) with { Parameters = schema.Parameters };

    /// <summary>Builds the report against a schema, without reading data or inheriting document scripts.</summary>
    public ReportDefinition Build(IEnumerable<DataSourceDefinition> schema)
    {
        var sources = schema.ToArray();
        if (Validate(sources).FirstOrDefault(issue => issue.IsError) is { } issue)
            throw new ArgumentException(string.Format(issue.Message, issue.Field), issue.Path);
        var page = EffectivePage;
        var width = page.GetColumnWidth();
        var report = ReportDefinition.Empty(Name.Trim()) with { PageSetup = page, DataSources = new(sources) };
        if (Template == ReportTemplate.Blank) return report with { Detail = DetailBand.Empty with { Height = Mm(30) } };

        var source = sources.First(d => d.Name == Source);
        var fields = Fields?.Distinct().ToArray() ?? [];
        var captions = BlueprintField.From(source).ToDictionary(field => field.Name, field => field.Caption);
        var sorts = Ordering().ToList();
        var filter = string.IsNullOrWhiteSpace(Filter) ? null : Filter.Trim();
        var detail = new DetailBand(Mm(7), [], DataSetName: Source, FilterExpression: filter, SortExpressions: new(sorts));
        var amount = Total is null ? "" : Count ? $"Count({Field(Total)})" : $"Sum({Field(Total)})";
        if (Template == ReportTemplate.Matrix) return BuildMatrix(report, source, captions, width);
        if (IsBusinessDocument) return BuildBusinessDocument(report, source, detail, fields, captions, width);

        detail = detail with { Elements = Row(fields, width, false, captions), CanGrow = true };
        if (Template == ReportTemplate.MasterDetail)
        {
            var link = source.Relations.First(r => r.Name == Relation && r.ParentSource == source.Name);
            var child = sources.First(s => s.Name == link.ChildSource);
            var childCaptions = BlueprintField.From(child).ToDictionary(field => field.Name, field => field.Caption);
            var columns = ChildColumns ?? child.Fields.Select(f => new BlueprintColumn(f.Name)).ToArray();
            detail = detail with
            {
                SubDetails = new([new("Items", link.Name, Mm(7), ListRow(columns, width, false, childCaptions),
                Header: new(BandKind.GroupHeader, Mm(7), ListRow(columns, width, true, childCaptions)))])
            };
        }
        report = report with { Detail = detail };
        report = report with { PageHeader = new(BandKind.PageHeader, Mm(7), Row(fields, width, true, captions)) };
        if (Levels.Count > 0)
            report = report with { Groups = new(Levels.Select((key, index) => CreateLevel(key, index, width))) };
        return !GrandTotal || Total is null && !CountRows ? report :
            report with { ReportFooter = Summary(BandKind.ReportFooter, CountRows ? "CountRows()" : amount, width) };
    }

    private ReportBand Summary(BandKind kind, string expression, Unit width) => new(kind, Mm(9),
        new([new TextBoxElement
        {
            Expression = Count || CountRows ? $"Total: {{{expression}}}" : $"Total: {{{expression}:N2}}",
            Bounds = new(Unit.Zero, Unit.Zero, width, Mm(8)), Style = Heading with { HorizontalAlignment = HorizontalAlignment.Right }
        }]));

    private EquatableArray<ReportElement> Row(string[] fields, Unit width, bool header,
        IReadOnlyDictionary<string, string> captions)
    {
        if (IsList && Columns.Count > 0) return ListRow(Columns, width, header, captions);
        var cells = new List<ReportElement>();
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            var x = width.Mils * i / fields.Length;
            var right = width.Mils * (i + 1) / fields.Length;
            var box = new Rectangle(new Unit(x), Unit.Zero, new Unit(right - x), Mm(6));
            cells.Add(header ? new LabelElement { Bounds = box, Text = captions[field], Style = Heading }
                : new TextBoxElement { Bounds = box, Expression = Token(field), CanGrow = true });
        }
        return new(cells);
    }
}
