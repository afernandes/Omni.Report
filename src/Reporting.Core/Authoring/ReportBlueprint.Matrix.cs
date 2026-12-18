using Reporting.Bands;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Authoring;

public sealed partial record ReportBlueprint
{
    /// <summary>Row dimensions from outer to inner.</summary>
    public IReadOnlyList<BlueprintKey>? MatrixRows { get; init; }
    /// <summary>Column dimensions from outer to inner.</summary>
    public IReadOnlyList<BlueprintKey>? MatrixColumns { get; init; }
    /// <summary>Ordered values repeated for every column intersection.</summary>
    public IReadOnlyList<BlueprintMeasure>? Measures { get; init; }
    /// <summary>Optional parent source for a matrix repeated in detail.</summary>
    public string? MasterSource { get; init; }
    /// <summary>Optional field printed above each parent's matrix.</summary>
    public string? MasterCaption { get; init; }
    /// <summary>Include subtotal and grand total rows.</summary>
    public bool RowTotals { get; init; } = true;
    /// <summary>Include subtotal and grand total columns.</summary>
    public bool ColumnTotals { get; init; } = true;
    /// <summary>Caption for grand totals on both axes.</summary>
    public string MatrixGrandTotalLabel { get; init; } = "Grand total";
    /// <summary>Minimum physical column width before horizontal pagination. Zero fits the page.</summary>
    public double MinColumnWidthMm { get; init; } = 18;

    /// <summary>Set both axes and the values of a matrix.</summary>
    public ReportBlueprint WithMatrix(IEnumerable<BlueprintKey> rows, IEnumerable<BlueprintKey> columns,
        params BlueprintMeasure[] measures) => this with
        {
            Template = ReportTemplate.Matrix,
            MatrixRows = rows.ToArray(),
            MatrixColumns = columns.ToArray(),
            Measures = measures.ToArray()
        };

    /// <summary>Bind each matrix to the current parent record.</summary>
    public ReportBlueprint ForMaster(string source, string relation, string? caption = null) =>
        this with { MasterSource = source, Relation = relation, MasterCaption = caption };

    /// <summary>Configure both subtotal axes independently.</summary>
    public ReportBlueprint WithMatrixTotals(bool rows, bool columns) =>
        this with { RowTotals = rows, ColumnTotals = columns };

    private IReadOnlyList<BlueprintKey> Rows => MatrixRows ?? (Group is null ? [] : [new(Group)]);
    private IReadOnlyList<BlueprintKey> Axes => MatrixColumns ?? (Column is null ? [] : [new(Column)]);
    private IReadOnlyList<BlueprintMeasure> Values => Measures ?? (Total is null ? [] :
        [new(Total, Total, Count ? TablixAggregation.Count : TablixAggregation.Sum, ConfirmNumeric: ConfirmNumeric)]);

    /// <summary>Only unambiguous relations with existing keys can bind the source to a parent.</summary>
    public static IEnumerable<DataRelation> MatrixRelations(IEnumerable<DataSourceDefinition> sources, DataSourceDefinition child)
    {
        var fields = BlueprintField.From(child);
        foreach (var parent in sources.Where(p => p.Name != child.Name))
        {
            foreach (var link in parent.Relations)
            {
                if (link.ParentSource == parent.Name && link.ChildSource == child.Name &&
                    !string.IsNullOrWhiteSpace(link.Name) &&
                    parent.Relations.Count(r => string.Equals(r.Name, link.Name, StringComparison.OrdinalIgnoreCase)) == 1 &&
                    parent.Fields.Any(f => f.Name == link.ParentField) && fields.Any(f => f.Name == link.ChildField))
                {
                    yield return link;
                }
            }
        }
    }

    private void ValidateMatrix(List<BlueprintIssue> issues, DataSourceDefinition[] sources, DataSourceDefinition source,
        IReadOnlyDictionary<string, BlueprintField> catalog)
    {
        if (Rows.Count == 0 || Rows.Any(k => !catalog.ContainsKey(k.Field)) || Rows.DistinctBy(k => k.Field).Count() != Rows.Count)
            issues.Add(new("group.required", nameof(Group), "Choose distinct row fields."));
        if (Axes.Count == 0 || Axes.Any(k => !catalog.ContainsKey(k.Field)) ||
            Rows.Concat(Axes).DistinctBy(k => k.Field).Count() != Rows.Count + Axes.Count)
        {
            issues.Add(new("column.invalid", nameof(Column), "Choose distinct column fields outside the row axis."));
        }
        if (!double.IsFinite(MinColumnWidthMm) || MinColumnWidthMm < 0 || MinColumnWidthMm > EffectivePage.GetColumnWidth().ToMm())
            issues.Add(new("matrix.width", nameof(MinColumnWidthMm), "Review the minimum column width."));
        if (MasterSource is not null)
        {
            var parent = sources.FirstOrDefault(s => s.Name == MasterSource);
            if (parent is null || !MatrixRelations(sources, source).Any(r => r.ParentSource == MasterSource && r.Name == Relation)
                || MasterCaption is not null && !BlueprintField.From(parent).Any(f => f.Name == MasterCaption))
            {
                issues.Add(new("matrix.master", nameof(MasterSource), "Select a valid master relation or choose all records."));
            }
        }
        if (Values.Count == 0) issues.Add(new("measure.required", nameof(Total), "Choose a measure and an aggregation."));
        for (var index = 0; index < Values.Count; index++)
        {
            var value = Values[index];
            var path = Measures is null ? nameof(Total) : $"Measures[{index}]";
            if (string.IsNullOrWhiteSpace(value.Title) || !Enum.IsDefined(value.Aggregation))
                issues.Add(new("measure.title", path, "Enter a value title and select Sum or Count."));
            if (!string.IsNullOrWhiteSpace(value.Format))
            {
                try
                {
                    if (value.Format.Length > 64 || value.Format.Length > 1 && char.IsLetter(value.Format[0]) &&
                        value.Format[1..].All(char.IsDigit) && (!int.TryParse(value.Format[1..], out var precision) || precision > 28))
                    {
                        throw new FormatException();
                    }
                    if (value.Format.IndexOfAny(['{', '}']) >= 0) throw new FormatException();
                    _ = 1m.ToString(value.Format, System.Globalization.CultureInfo.InvariantCulture);
                }
                catch (FormatException)
                {
                    issues.Add(new("measure.format", path, "Review the numeric format for {0}.", value.Title));
                }
            }
            if (value.Field is null && value.Aggregation == TablixAggregation.Count) continue;
            if (value.Field is null || !catalog.TryGetValue(value.Field, out var field))
            {
                issues.Add(new("measure.required", path, "Choose a measure and an aggregation."));
            }
            else if (value.Aggregation == TablixAggregation.Sum && !field.IsNumeric && !(field.IsUnknown && value.ConfirmNumeric))
            {
                issues.Add(field.IsUnknown
                    ? new("measure.unknown", path, "Confirm the numeric type of {0} before summing.", value.Field)
                    : new("measure.numeric", path, "Choose a numeric field for Sum or use Count for {0}.", value.Field));
            }
        }
    }

    private ReportDefinition BuildMatrix(ReportDefinition report, DataSourceDefinition source,
        IReadOnlyDictionary<string, string> captions, Unit width)
    {
        static TablixGroup Axis(BlueprintKey key, string prefix, int index) =>
            new($"{prefix}{index}", Field(key.Field), Field(key.Field), key.Descending);
        var corner = new TablixCell(0, 0, new LabelElement { Text = captions[Rows[0].Field], Style = Heading });
        var cells = new List<TablixCell>();
        foreach (var value in Values)
        {
            var operand = value.Field is null ? "1" : Field(value.Field);
            cells.Add(new TablixCell(1, cells.Count + 1, new TextBoxElement
            {
                Expression = $"{value.Aggregation}({operand})",
                Style = Style.Default with { Format = string.IsNullOrWhiteSpace(value.Format) ? null : value.Format.Trim() }
            })
            { MeasureTitle = value.Title.Trim() });
        }
        var elements = new List<ReportElement>();
        var top = Unit.Zero;
        if (MasterSource is not null && MasterCaption is not null)
        {
            top = Mm(8);
            elements.Add(new TextBoxElement { Expression = Token(MasterCaption), Style = Heading, Bounds = new(Unit.Zero, Unit.Zero, width, top) });
        }
        elements.Add(new TablixElement
        {
            Bounds = new(Unit.Zero, top, width, Mm(24)),
            DataSetName = source.Name,
            MasterRelation = MasterSource is null ? null : Relation,
            RowGroups = new(Rows.Select((k, i) => Axis(k, "Rows", i))),
            ColumnGroups = new(Axes.Select((k, i) => Axis(k, "Cols", i))),
            Cells = new([corner]),
            GrandTotalLabel = MatrixGrandTotalLabel,
            RowSubtotals = RowTotals,
            ColumnSubtotals = ColumnTotals,
            MinColumnWidth = Mm(MinColumnWidthMm)
        }.WithMeasures(cells));
        var filter = string.IsNullOrWhiteSpace(Filter) ? source.FilterExpression :
            string.IsNullOrWhiteSpace(source.FilterExpression) ? Filter.Trim() : $"({source.FilterExpression}) and ({Filter.Trim()})";
        return report with
        {
            DataSources = new(report.DataSources.Select(d => d == source ? d with
            {
                FilterExpression = filter,
                SortExpressions = Sort is null ? d.SortExpressions : new(Ordering().Concat(d.SortExpressions))
            } : d)),
            Detail = new DetailBand(top + Mm(24), new(elements), DataSetName: MasterSource, CanGrow: true)
        };
    }
}
