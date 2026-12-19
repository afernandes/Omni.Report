namespace Reporting.DataSources;

/// <summary>Transient discovery result. Never stored in the report definition.</summary>
public sealed record SourceSnapshot(IReadOnlyList<ReportField> Fields,
    IReadOnlyList<IReportRecord> Rows, IReadOnlyList<string> Collections);
