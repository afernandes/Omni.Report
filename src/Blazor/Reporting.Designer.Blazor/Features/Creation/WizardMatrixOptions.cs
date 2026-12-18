using Reporting.Authoring;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Features.Creation;

public sealed class WizardMatrixOptions
{
    private readonly ReportDefinition _schema;
    public DataSourceDefinition Source { get; }
    public IReadOnlyList<BlueprintField> Fields { get; }
    public List<BlueprintKey> Rows { get; } = [];
    public List<BlueprintKey> Columns { get; } = [];
    public List<BlueprintMeasure> Measures { get; } = [];
    public DataRelation[] Links { get; }
    public DataRelation? Master { get; private set; }
    public IReadOnlyList<BlueprintField> Captions { get; private set; } = [];
    public string? Caption { get; set; }
    public bool RowTotals { get; set; } = true;
    public bool ColumnTotals { get; set; } = true;
    public double Width { get; set; } = 18;

    public WizardMatrixOptions(ReportDefinition schema, DataSourceDefinition source)
    {
        _schema = schema;
        Source = source;
        Fields = BlueprintField.From(source);
        Links = ReportBlueprint.MatrixRelations(schema.DataSources, source).ToArray();
        var plan = ReportBlueprint.Suggest("", ReportTemplate.Matrix, PageSetup.A4Portrait, source);
        if (plan.Group is not null) Rows.Add(new(plan.Group));
        if (plan.Column is not null) Columns.Add(new(plan.Column));
        if (plan.Total is not null) Measures.Add(new(plan.Total, Fields.First(f => f.Name == plan.Total).Caption));
    }

    public void SelectMaster(int index)
    {
        Master = Links.ElementAtOrDefault(index);
        Captions = Master is null ? [] : BlueprintField.From(_schema.DataSources.First(s => s.Name == Master.ParentSource));
        Caption = Captions.FirstOrDefault(field => field.DataType == typeof(string))?.Name ?? Master?.ParentField;
    }

    public ReportBlueprint Apply(ReportBlueprint plan)
    {
        var matrix = (plan with { Sort = null, Relation = null, MinColumnWidthMm = Width })
            .WithMatrix(Rows, Columns, Measures.ToArray()).WithMatrixTotals(RowTotals, ColumnTotals);
        return Master is null ? matrix : matrix.ForMaster(Master.ParentSource, Master.Name, string.IsNullOrEmpty(Caption) ? null : Caption);
    }
}
