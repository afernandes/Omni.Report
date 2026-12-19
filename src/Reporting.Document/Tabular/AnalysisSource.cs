namespace Reporting.Layout.Tabular;

/// <summary>Produces an authorized projection on demand with backpressure from the sink.</summary>
public delegate Task AnalysisSource(IAnalysisSink sink, CancellationToken cancellationToken);
