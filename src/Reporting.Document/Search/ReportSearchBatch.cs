namespace Reporting.Layout;

/// <summary>Incremental matches and the number of fully scanned pages, including pages without matches.</summary>
public sealed record ReportSearchBatch(int PagesScanned, IReadOnlyList<ReportSearchMatch> Matches);
