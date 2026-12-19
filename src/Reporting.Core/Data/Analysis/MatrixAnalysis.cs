using Reporting.Bands;
using Reporting.Elements;

namespace Reporting.Data;

/// <summary>Identifies one logical matrix independently of its rendered tiles.</summary>
public sealed record MatrixAnalysis(IBand Band, TablixElement Matrix, string Source, DataRelation? Master)
{
    /// <summary>Top-level matrices that can be selected explicitly in the report.</summary>
    public static IEnumerable<TablixElement> Candidates(ReportDefinition report)
        => Bands(report).SelectMany(b => b.Elements.OfType<TablixElement>()).Where(t => t.IsMatrix());

    private static IEnumerable<IBand> Bands(ReportDefinition report)
    {
        if (report.ReportHeader is not null) yield return report.ReportHeader;
        yield return report.Detail;
        if (report.ReportFooter is not null) yield return report.ReportFooter;
    }

    /// <summary>Validates that the selected region resolves to exactly one source and optional master.</summary>
    public static MatrixAnalysis Resolve(ReportDefinition report, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var matches = Bands(report).SelectMany(b => b.Elements.OfType<TablixElement>()
            .Where(t => t.Id == id && t.IsMatrix()).Select(t => (Band: b, Table: t))).ToArray();
        if (matches.Length != 1 || report.Detail.SubDetails.Count != 0)
        {
            throw new InvalidOperationException("Select a unique matrix without subdetails.");
        }
        var (band, matrix) = matches[0];
        var master = matrix.ResolveMasterRelation(report);
        if (master is not null && band is not DetailBand ||
            master is null && (!string.IsNullOrWhiteSpace(matrix.MasterRelation) ||
                band is DetailBand && !string.IsNullOrWhiteSpace(report.Detail.DataSetName)))
        {
            throw new InvalidOperationException("A repeating matrix requires an explicit master relation.");
        }
        var source = master?.ChildSource ?? matrix.DataSetName;
        if (string.IsNullOrWhiteSpace(source))
        {
            source = report.Detail.DataSetName ?? (report.DataSources.Count == 1 ? report.DataSources[0].Name : null);
        }
        if (string.IsNullOrWhiteSpace(source) || report.DataSources.Count(d => d.Name == source) != 1 ||
            matrix.GetMeasureCells().Count == 0)
        {
            throw new InvalidOperationException("The selected matrix requires a dataset and measures.");
        }
        return new(band, matrix, source, master);
    }

    /// <summary>Number of stable columns before any dynamic periods in rectangular output.</summary>
    public int RowWidth => (Master is null ? 0 : 1) + Matrix.RowGroups.Count(g => !string.IsNullOrWhiteSpace(g.GroupExpression));

    /// <summary>Builds the ordered authorization contract for the master, axes and measures.</summary>
    public AnalysisProjection Project(string name, bool rectangular, int? groupColumn = null)
    {
        var columns = new List<AnalysisColumn>();
        if (Master is { } relation)
        {
            columns.Add(new(relation.ParentSource, $"Fields.{relation.ParentSource}.{relation.ParentField}"));
        }
        foreach (var group in Matrix.RowGroups.Concat(Matrix.ColumnGroups))
        {
            if (string.IsNullOrWhiteSpace(group.GroupExpression)) continue;
            var expression = group.GroupExpression;
            var title = expression.StartsWith("Fields.", StringComparison.Ordinal) ? expression.Split('.')[^1] : group.Name;
            columns.Add(new(string.IsNullOrWhiteSpace(title) ? expression : title, expression, AnalysisValueType.Text));
        }
        foreach (var cell in Matrix.GetMeasureCells())
        {
            var box = (TextBoxElement)cell.Content!;
            columns.Add(new(cell.MeasureTitle ?? box.Name ?? $"Measure {cell.ColumnIndex}", box.Expression,
                AnalysisValueType.Number, box.Style.Format));
        }
        if (rectangular && groupColumn >= RowWidth)
        {
            throw new InvalidOperationException("Group rectangular output by a row dimension or master key.");
        }
        var projection = new AnalysisProjection(name, Source, new(columns))
        {
            MatrixId = Matrix.Id,
            Rectangular = rectangular,
            GroupColumn = groupColumn
        };
        projection.Validate();
        return projection;
    }
}
