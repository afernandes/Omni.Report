using System.Collections;

namespace Reporting.Layout.Internal;

internal sealed class RepDocPageReader(RepDocPageSource owner, List<int>? selection, int count,
    CancellationToken token, int cacheBytes) : IRenderedPageReader
{
    private readonly Lock _gate = new();
    private PageContentCache? _cache = cacheBytes > 0 ? new(cacheBytes, count) : null;
    private bool _disposed;

    public int Count => count;
    public RenderedPage this[int index]
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if ((uint)index >= (uint)count) throw new ArgumentOutOfRangeException(nameof(index));
                return owner.ReadLeased(selection?[index] ?? index, token, _cache);
            }
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator()
    {
        for (int i = 0; i < count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _cache = null;
            owner.Release();
        }
    }
}
