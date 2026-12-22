using System.Buffers.Text;

namespace Reporting.Layout.Internal;

/// <summary>Shares immutable content only after each entry has passed its own integrity check.</summary>
internal sealed class PageContentCache(int budget, int selectionSize)
{
    // A sliding window smaller than a sequential scan will miss again on the second pass.
    private readonly int _capacity = selectionSize <= 8 ? 8 : 1;
    private readonly List<(ReadOnlyMemory<byte> Body, int Additional, RenderedPage Page, long Cost)> _entries = [];
    private long _used;

    internal RenderedPage? Find(byte[] bytes, PageDescriptor descriptor, out ReadOnlyMemory<byte> body)
    {
        body = default;
        // Only the canonical leading number may differ. All other encodings use the full decoder.
        ReadOnlySpan<byte> prefix = "{\"pageNumber\":"u8;
        if (bytes.Length * 2L + descriptor.ExpansionCost > budget ||
            !bytes.AsSpan().StartsWith(prefix))
        {
            return null;
        }

        var tail = bytes.AsSpan(prefix.Length);
        if (tail.IsEmpty || tail[0] is < (byte)'1' or > (byte)'9' ||
            !Utf8Parser.TryParse(tail, out int number, out int consumed) ||
            consumed >= tail.Length || tail[consumed] != ',')
        {
            return null;
        }

        body = bytes.AsMemory(prefix.Length + consumed);
        foreach (var entry in _entries)
        {
            if (entry.Additional == descriptor.AdditionalRectangles && entry.Body.Span.SequenceEqual(body.Span))
            {
                return entry.Page with { PageNumber = number };
            }
        }
        return null;
    }

    internal void Store(ReadOnlyMemory<byte> body, PageDescriptor descriptor, RenderedPage page)
    {
        if (body.IsEmpty) return;
        long cost = 2L * descriptor.Length + 256L * page.Primitives.Count;
        if (cost > budget) return;

        while (_entries.Count == _capacity || _used + cost > budget)
        {
            _used -= _entries[0].Cost;
            _entries.RemoveAt(0);
        }
        _entries.Add((body, descriptor.AdditionalRectangles, page, cost));
        _used += cost;
    }
}
