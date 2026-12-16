namespace Reporting.Layout.Internal;

internal sealed class ReportSectionIndex
{
    private readonly List<ReportSection> _sections = [];
    private readonly HashSet<(string? Anchor, string Label, int UnanchoredPage, int? Parent)> _seen = [];

    private readonly HashSet<int> _occurrences = [];

    public IReadOnlyList<ReportSection> Sections { get; }

    public ReportSectionIndex() => Sections = _sections.AsReadOnly();

    public void AddPage(RenderedPage page, int pageIndex)
    {
        foreach (var primitive in page.Primitives)
        {
            string? anchor = string.IsNullOrWhiteSpace(primitive.BookmarkId) ? null : primitive.BookmarkId;
            string? label = primitive.DocMapLabel;
            if (string.IsNullOrWhiteSpace(label))
            {
                if (anchor is null) continue;
                label = anchor.StartsWith("bm-", StringComparison.Ordinal) && anchor.Length > 3 ? anchor[3..] : anchor;
            }
            // Only earlier targets may be parents. Missing, forward and cyclic references
            // cannot create loops. The first physical occurrence wins over a reprint.
            int? parent = primitive.ParentSectionOccurrenceId is > 0 and int ancestor && _occurrences.Contains(ancestor)
                ? ancestor : null;
            int? id = primitive.SectionOccurrenceId is > 0 ? primitive.SectionOccurrenceId : null;
            if (id is int target)
            {
                if (!_occurrences.Add(target)) continue;
            }
            else if (!_seen.Add((anchor, label, anchor is null ? pageIndex : -1, parent)))
            {
                continue;
            }
            _sections.Add(new ReportSection(label, anchor, pageIndex, new(primitive.Bounds.X, primitive.Bounds.Y))
            {
                OccurrenceId = id,
                ParentOccurrenceId = parent
            });
        }
    }

    public void Clear()
    {
        _sections.Clear();
        _seen.Clear();
        _occurrences.Clear();
    }
}
