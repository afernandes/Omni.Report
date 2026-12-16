using Reporting.Geometry;

namespace Reporting.Layout;

/// <summary>One occurrence in a physical text primitive. Page, primitive and UTF-16 offsets are zero-based.</summary>
public sealed record ReportSearchMatch(int PageIndex, int PrimitiveIndex, int Start, int Length,
    Rectangle Bounds, string Before, string Found, string After)
{
    /// <summary>Group header in effect at this location, including on a continuation page.</summary>
    public int? SectionOccurrenceId { get; init; }
}
