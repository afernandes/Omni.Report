using System.Collections;
using Reporting.Layout;

namespace Reporting.Output.Tests;

internal sealed class ObservedPages(IReadOnlyList<RenderedPage> pages) : IRenderedPageReader
{
    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;

    public List<int> Reads { get; } = [];
    public int Count => pages.Count;
    public RenderedPage this[int index]
    {
        get
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Reads.Add(index);
            return pages[index];
        }
    }

    public IEnumerator<RenderedPage> GetEnumerator() => Enumerable.Range(0, Count).Select(i => this[i]).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
