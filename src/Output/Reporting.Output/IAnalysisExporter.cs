using Reporting.Layout.Tabular;

namespace Reporting.Output;

/// <summary>Writes already authorized records without access to report definitions or source registries.</summary>
public interface IAnalysisExporter
{
    /// <summary>Consumes a deferred projection without requiring an in-memory table.</summary>
    Task ExportAnalysisAsync(AnalysisSource source, Stream output, CancellationToken cancellationToken = default);

    /// <summary>Writes a continuous table to the supplied stream without closing it.</summary>
    Task ExportAnalysisAsync(AnalysisTable table, Stream output, CancellationToken cancellationToken = default);
}
