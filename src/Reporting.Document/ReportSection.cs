using Reporting.Geometry;

namespace Reporting.Layout;

/// <summary>A named navigation target on a zero-based physical page.</summary>
public sealed record ReportSection(string Label, string? BookmarkId, int PageIndex, Point Position = default)
{
    /// <summary>Physical group target, independent of label and bookmark text.</summary>
    public int? OccurrenceId { get; init; }

    /// <summary>Previously emitted ancestor, or null for an independent destination.</summary>
    public int? ParentOccurrenceId { get; init; }
}
