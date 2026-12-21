using Reporting.Layout.Primitives;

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
            if (primitive is Primitives.DrawTextPrimitive text && text.Navigation.Count > 0)
            {
                foreach (var line in text.Lines)
                {
                    foreach (var fragment in line.Fragments)
                    {
                        int key = fragment.NavigationId;
                        if (key <= 0 || key > text.Navigation.Count ||
                            text.Navigation[key - 1].BookmarkId is not { Length: > 3 } idValue ||
                            text.VisibleBounds(fragment) is not { } visible ||
                            !_seen.Add((idValue, idValue[3..], -1, null)))
                        {
                            continue;
                        }
                        _sections.Add(new ReportSection(idValue[3..], idValue, pageIndex,
                            visible.Location));
                    }
                }
            }
            string? anchor = string.IsNullOrWhiteSpace(primitive.BookmarkId) ? null : primitive.BookmarkId;
            string? label = primitive.DocMapLabel;
            if (string.IsNullOrWhiteSpace(label))
            {
                if (anchor is null) continue;
                label = anchor.StartsWith("bm-", StringComparison.Ordinal) && anchor.Length > 3 ? anchor[3..] : anchor;
            }
            if (primitive.VisibleBounds() is not { } area) continue;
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
            _sections.Add(new ReportSection(label, anchor, pageIndex, area.Location)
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
