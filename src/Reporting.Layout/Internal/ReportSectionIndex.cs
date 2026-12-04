namespace Reporting.Layout.Internal;

internal sealed class ReportSectionIndex
{
    private readonly List<ReportSection> _sections = [];
    private readonly HashSet<(string? Anchor, string Label, int UnanchoredPage)> _seen = [];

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
            // One element may emit many primitives or repeat as a page header. A group expression
            // can also produce different labels from the same element id on successive pages.
            if (_seen.Add((anchor, label, anchor is null ? pageIndex : -1)))
            {
                _sections.Add(new ReportSection(label, anchor, pageIndex, new(primitive.Bounds.X, primitive.Bounds.Y)));
            }
        }
    }

    public void Clear()
    {
        _sections.Clear();
        _seen.Clear();
    }
}
