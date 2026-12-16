using System.Globalization;
using System.Text;
using Reporting.Geometry;
using Reporting.Layout.Primitives;

namespace Reporting.Layout;

/// <summary>Searches displayed text in physical page order. No rendering or report execution is required.</summary>
public sealed class ReportTextSearch
{
    private readonly string _query;
    private readonly CompareInfo _comparison;
    private readonly CompareOptions _options;
    private readonly bool _wholeWord;

    /// <summary>Creates a literal search using the specified culture or the current culture.</summary>
    public ReportTextSearch(string query, bool matchCase = false, bool wholeWord = false, CultureInfo? culture = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        _query = query;
        _comparison = (culture ?? CultureInfo.CurrentCulture).CompareInfo;
        _options = matchCase ? CompareOptions.None : CompareOptions.IgnoreCase;
        _wholeWord = wholeWord;
    }

    /// <summary>Enumerates batches from an in-memory document. Resume after a match from the same search.</summary>
    public IEnumerable<ReportSearchBatch> Find(RenderedReport report, ReportSearchMatch? after = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        return Scan(report.PageCount, index => report.Pages[index], after, cancellationToken);
    }

    /// <summary>Holds a reader only while enumerating. The caller retains ownership of the source.</summary>
    public IEnumerable<ReportSearchBatch> Find(IPreparedPageSource source, ReportSearchMatch? after = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var reader = source.OpenPages(cancellationToken: cancellationToken);
        foreach (var batch in Scan(reader.Count, index => reader[index], after, cancellationToken))
        {
            yield return batch;
        }
    }

    private IEnumerable<ReportSearchBatch> Scan(int count, Func<int, RenderedPage> read,
        ReportSearchMatch? after, CancellationToken token)
    {
        var matches = new List<ReportSearchMatch>();
        int first = after?.PageIndex ?? 0;
        for (int p = first; p < count; p++)
        {
            token.ThrowIfCancellationRequested();
            var page = read(p);
            int start = p == first ? after?.PrimitiveIndex ?? 0 : 0;
            int? section = null;
            for (int i = 0; i < page.Primitives.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var primitive = page.Primitives[i];
                if (primitive.SectionOccurrenceId is not null || primitive.BookmarkId is not null ||
                    primitive.DocMapLabel is not null)
                {
                    section = primitive.SectionOccurrenceId;
                }
                if (i < start || primitive is not DrawTextPrimitive text) continue;
                if (VisibleBounds(text) is not { } bounds) continue;

                int offset = p == first && i == start && after is not null ? checked(after.Start + after.Length) : 0;
                string value = text.Text;
                while (offset < value.Length)
                {
                    token.ThrowIfCancellationRequested();
                    int found = _comparison.IndexOf(value.AsSpan(offset), _query.AsSpan(), _options, out int length);
                    if (found < 0 || length == 0) break;
                    int index = offset + found;
                    offset = index + length;
                    if (_wholeWord && (IsWord(value, index - 1) || IsWord(value, offset))) continue;
                    int from = Math.Max(0, index - 36);
                    int to = Math.Min(value.Length, offset + 48);
                    if (from > 0 && char.IsLowSurrogate(value[from])) from--;
                    if (to < value.Length && char.IsLowSurrogate(value[to])) to++;
                    matches.Add(new(p, i, index, length, bounds,
                        (from > 0 ? "…" : "") + value[from..index], value[index..offset],
                        value[offset..to] + (to < value.Length ? "…" : ""))
                    {
                        SectionOccurrenceId = section
                    });
                    if (matches.Count < 50) continue;
                    yield return new(p, matches);
                    matches = [];
                }
            }
            if (matches.Count > 0 || (p - first + 1) % 10 == 0 || p + 1 == count)
            {
                yield return new(p + 1, matches);
                matches = [];
            }
        }
    }

    private static Rectangle? VisibleBounds(DrawTextPrimitive text)
    {
        Rectangle? bounds = text.Bounds;
        if (text.ClipBounds is { } outer) bounds = Intersect(text.Bounds, outer);
        foreach (var clip in text.AdditionalClips)
        {
            if (bounds is not { } current) return null;
            bounds = Intersect(current, clip.Bounds);
        }
        return bounds;
    }

    private static Rectangle? Intersect(Rectangle bounds, Rectangle clip)
    {
        var left = bounds.X > clip.X ? bounds.X : clip.X;
        var top = bounds.Y > clip.Y ? bounds.Y : clip.Y;
        var right = bounds.Right < clip.Right ? bounds.Right : clip.Right;
        var bottom = bounds.Bottom < clip.Bottom ? bounds.Bottom : clip.Bottom;
        if (right <= left || bottom <= top) return null;
        return new Rectangle(left, top, right - left, bottom - top);
    }

    private static bool IsWord(string value, int index)
    {
        if (index < 0 || index >= value.Length) return false;
        if (index > 0 && char.IsLowSurrogate(value[index])) index--;
        return Rune.TryGetRuneAt(value, index, out var rune) &&
            (Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.ConnectorPunctuation
                or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark);
    }
}
