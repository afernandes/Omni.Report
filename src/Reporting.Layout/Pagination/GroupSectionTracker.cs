using Reporting.Layout.Primitives;

namespace Reporting.Layout.Pagination;

/// <summary>Tracks only named header elements. A continuation reuses the original destinations.</summary>
internal sealed class GroupSectionTracker
{
    private readonly Dictionary<int, Dictionary<(string?, string?), int>> _headers = [];
    private readonly SortedDictionary<int, int> _roots = [];
    private int? _current;
    private int _nextId;

    internal IEnumerable<LayoutPrimitive> Header(IEnumerable<LayoutPrimitive> primitives, int depth, bool continuation)
    {
        if (!continuation) _headers[depth] = [];
        var targets = _headers[depth];
        int? parent = Parent(depth);
        foreach (var primitive in primitives)
        {
            if (!IsTarget(primitive))
            {
                yield return primitive;
                continue;
            }
            var key = (primitive.SourceElementId, primitive.BookmarkId);
            if (!targets.TryGetValue(key, out int id))
            {
                id = ++_nextId;
                targets.Add(key, id);
                if (targets.Count == 1)
                {
                    _roots[depth] = id;
                    _current = Parent(int.MaxValue);
                }
            }
            yield return primitive with { SectionOccurrenceId = id, ParentSectionOccurrenceId = parent };
        }
    }

    internal void Close(int depth)
    {
        _headers.Remove(depth);
        if (_roots.Remove(depth)) _current = Parent(depth);
    }

    internal IEnumerable<LayoutPrimitive> Content(IEnumerable<LayoutPrimitive> primitives)
        => _current is int parent
            ? Attach(primitives, parent) : primitives;

    private static IEnumerable<LayoutPrimitive> Attach(IEnumerable<LayoutPrimitive> primitives, int parent)
    {
        foreach (var primitive in primitives)
        {
            yield return IsTarget(primitive) && primitive.SectionOccurrenceId is null
                ? primitive with { ParentSectionOccurrenceId = parent }
                : primitive;
        }
    }

    private static bool IsTarget(LayoutPrimitive primitive) =>
        !string.IsNullOrWhiteSpace(primitive.BookmarkId) || !string.IsNullOrWhiteSpace(primitive.DocMapLabel);

    private int? Parent(int depth)
    {
        // The first named target represents its group. Skip unnamed intermediate groups.
        int? parent = null;
        foreach (var (level, target) in _roots)
        {
            if (level >= depth) break;
            parent = target;
        }
        return parent;
    }
}
