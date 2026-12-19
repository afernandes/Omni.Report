using Reporting.Data;
using Reporting.Layout.Tabular;

namespace Reporting.Viewer.Blazor;

/// <summary>Host-approved region and deferred query for the current document only.</summary>
public sealed class ExcelAnalysis
{
    private readonly AnalysisSource _source;

    /// <summary>Use the same definition and parameter snapshot for the preview and the deferred query.</summary>
    public ExcelAnalysis(ReportDefinition definition, AnalysisSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var projection = definition.Analysis ?? throw new ArgumentException("Missing projection.", nameof(definition));
        projection.Validate();
        var width = projection.Rectangular ? MatrixAnalysis.Resolve(definition, projection.MatrixId!).RowWidth
            : projection.Columns.Count;
        Name = projection.Name;
        Columns = projection.Columns.Take(width).Select(c => c.Title.Trim()).ToArray();
        GroupColumn = projection.GroupColumn;
        _source = source;
    }

    internal string Name { get; }
    internal string[] Columns { get; }
    internal int? GroupColumn { get; }

    internal AnalysisSource Select(int? groupColumn)
    {
        if (groupColumn is int key && (key < 0 || key >= Columns.Length))
            throw new ArgumentOutOfRangeException(nameof(groupColumn));
        return (sink, token) => _source(new ExcelGroupingSink(sink, groupColumn, Name, Columns), token);
    }
}
