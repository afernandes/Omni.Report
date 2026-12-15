using Reporting.Geometry;

namespace Reporting.Layout;

/// <summary>A named navigation target on a zero-based physical page.</summary>
public sealed record ReportSection(string Label, string? BookmarkId, int PageIndex, Point Position = default);
