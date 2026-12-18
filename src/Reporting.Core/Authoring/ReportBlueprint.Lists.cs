using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Authoring;

public sealed partial record ReportBlueprint
{
    /// <summary>Presentation settings for the selected fields.</summary>
    public IReadOnlyList<BlueprintColumn> Columns { get; init; } = [];
    /// <summary>Fields printed for the selected relation. Null selects all physical fields.</summary>
    public IReadOnlyList<BlueprintColumn>? ChildColumns { get; init; }
    /// <summary>Outer to inner groups, including their sort direction.</summary>
    public IReadOnlyList<BlueprintKey> GroupKeys { get; init; } = [];
    /// <summary>Sorts applied inside the innermost group.</summary>
    public IReadOnlyList<BlueprintKey> SortKeys { get; init; } = [];
    /// <summary>Include row counts even for missing values.</summary>
    public bool CountRows { get; init; }
    /// <summary>Print totals in group footers.</summary>
    public bool Subtotals { get; init; } = true;
    /// <summary>Print a report total.</summary>
    public bool GrandTotal { get; init; } = true;

    /// <summary>Select and arrange the printed columns.</summary>
    public ReportBlueprint WithColumns(params BlueprintColumn[] columns) =>
        this with { Columns = columns.ToArray(), Fields = columns.Select(c => c.Field).ToArray() };

    /// <summary>Choose the relation and independently arrange its printed columns.</summary>
    public ReportBlueprint WithItems(string relation, params BlueprintColumn[] columns) =>
        this with { Relation = relation, ChildColumns = columns.ToArray() };

    /// <summary>Set the complete grouping hierarchy, outermost first.</summary>
    public ReportBlueprint GroupBy(params BlueprintKey[] keys) =>
        this with { GroupKeys = keys.ToArray(), Group = keys.FirstOrDefault()?.Field };

    /// <summary>Set sort criteria. Group keys always take precedence.</summary>
    public ReportBlueprint OrderBy(params BlueprintKey[] keys) =>
        this with { SortKeys = keys.ToArray(), Sort = null, Descending = false };

    /// <summary>Count all rows in the selected scopes, independently of field values.</summary>
    public ReportBlueprint WithRowCount(bool subtotals = true, bool grandTotal = true) =>
        this with { CountRows = true, Total = null, Count = false, Subtotals = subtotals, GrandTotal = grandTotal };

    /// <summary>Sum a field or count its non-null values in the selected scopes.</summary>
    public ReportBlueprint WithTotal(string field, bool count = false, bool subtotals = true, bool grandTotal = true) =>
        this with { CountRows = false, Total = field, Count = count, Subtotals = subtotals, GrandTotal = grandTotal };

    private bool IsList => Template is ReportTemplate.Grouped or ReportTemplate.Tabular or ReportTemplate.MasterDetail;
    private IReadOnlyList<BlueprintKey> Levels => !IsList ? [] : GroupKeys.Count > 0 ? GroupKeys :
        Template == ReportTemplate.Grouped && Group is not null ? [new(Group, Sort == Group && Descending)] : [];

    private IEnumerable<SortDescriptor> Ordering()
    {
        var keys = Levels.Concat(SortKeys);
        if (Sort is not null) keys = keys.Append(new(Sort, Descending));
        return keys.DistinctBy(key => key.Field).Select(key => new SortDescriptor(Field(key.Field),
            key.Descending ? SortDirection.Descending : SortDirection.Ascending));
    }

    private void ValidateList(List<BlueprintIssue> issues, IReadOnlyDictionary<string, BlueprintField> catalog, Unit width)
    {
        if (!IsList) return;
        foreach (var (keys, path) in new[] { (Levels, nameof(GroupKeys)), (SortKeys, nameof(SortKeys)) })
        {
            if (keys.Any(k => !catalog.ContainsKey(k.Field)) || keys.DistinctBy(k => k.Field).Count() != keys.Count)
                issues.Add(new("keys.invalid", path, "Select valid, distinct fields for each level."));
        }
        if ((CountRows || Total is not null) && !GrandTotal && (!Subtotals || Levels.Count == 0))
            issues.Add(new("scope.required", nameof(GrandTotal), "Select at least one total scope."));
        if (Columns.Count > 0 && !Columns.Select(c => c.Field).SequenceEqual(Fields ?? []))
            issues.Add(new("columns.mismatch", nameof(Columns), "Review the selected fields and their order."));
        CheckColumns(Columns, catalog, width, nameof(Columns), issues);
    }

    private static void CheckColumns(IReadOnlyList<BlueprintColumn> columns, IReadOnlyDictionary<string, BlueprintField> catalog,
        Unit width, string path, List<BlueprintIssue> issues)
    {
        if (columns.DistinctBy(c => c.Field).Count() != columns.Count || columns.Any(c => !catalog.ContainsKey(c.Field)))
            issues.Add(new("columns.invalid", path, "Select valid, distinct columns."));
        long used = 0;
        foreach (var column in columns)
        {
            if (column.Format?.IndexOfAny(['{', '}']) >= 0)
                issues.Add(new("format.invalid", path, "Enter a format without braces for {0}.", column.Field));
            if (column.WidthMm is not double mm) used += Mm(1).Mils;
            else if (!double.IsFinite(mm) || mm < 1 || mm > width.ToMm() + 0.013)
                issues.Add(new("width.invalid", path, "Review the width of {0} in millimeters.", column.Field));
            else used += Mm(mm).Mils;
        }
        if (used > width.Mils)
            issues.Add(new("width.overflow", path, "Columns exceed the printable width. Reduce widths or change orientation."));
    }

    private EquatableArray<ReportElement> ListRow(IReadOnlyList<BlueprintColumn> columns, Unit width,
        bool header, IReadOnlyDictionary<string, string> captions)
    {
        var remaining = width.Mils - columns.Sum(c => c.WidthMm is double mm ? Mm(mm).Mils : 0);
        var auto = columns.Count(c => c.WidthMm is null);
        var x = 0;
        var cells = new List<ReportElement>();
        foreach (var column in columns)
        {
            var size = column.WidthMm is double mm ? Mm(mm).Mils : remaining / auto--;
            if (column.WidthMm is null) remaining -= size;
            var bounds = new Rectangle(new Unit(x), Unit.Zero, new Unit(size), Mm(IsBusinessDocument ? Identity.LineMm : 6));
            var style = (IsBusinessDocument ? BusinessStyle(header ? "Heading" : "Body") : header ? Heading : Style.Default) with { HorizontalAlignment = column.Alignment };
            var format = string.IsNullOrWhiteSpace(column.Format) ? "" : ":" + column.Format.Trim();
            cells.Add(header
                ? new LabelElement { Bounds = bounds, Text = string.IsNullOrWhiteSpace(column.Title) ? captions[column.Field] : column.Title, Style = style }
                : new TextBoxElement { Bounds = bounds, Expression = $"{{{Field(column.Field)}{format}}}", Style = style, CanGrow = true });
            x += size;
        }
        return new(cells);
    }

    private GroupBand CreateLevel(BlueprintKey key, int index, Unit width)
    {
        var header = new ReportBand(BandKind.GroupHeader, Mm(8),
            new([new TextBoxElement { Expression = Token(key.Field), Style = Heading, Bounds = new(Unit.Zero, Unit.Zero, width, Mm(7)) }]));
        var aggregate = CountRows ? "CountRows('Group')" : $"{(Count ? "Count" : "Sum")}({Field(Total!)}, 'Group')";
        return new(index == 0 ? "Group" : $"Group{index + 1}", Field(key.Field), header,
            !Subtotals || Total is null && !CountRows ? null : Summary(BandKind.GroupFooter, aggregate, width));
    }
}
