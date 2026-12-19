namespace Reporting.Layout.Tabular;

/// <summary>Receives a schema followed by rows in report order. Calls are serialized.</summary>
public interface IAnalysisSink
{
    /// <summary>Opens the projection once, before the first row, including empty results.</summary>
    void Start(AnalysisTable schema);

    /// <summary>Consumes one stable, immutable row matching the supplied schema.</summary>
    void WriteRow(IReadOnlyList<object?> row);
}
