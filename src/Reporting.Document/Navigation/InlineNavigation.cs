namespace Reporting.Layout;

/// <summary>Resolved navigation for a span, independent of the source report and its expressions.</summary>
public sealed record InlineNavigation(string? BookmarkId, string? LinkTarget, ReportDrillthrough? Drillthrough, bool OverridesAction);
